using System.Globalization;
using System.Runtime.InteropServices;

// System CPU and memory for the dashboard header. CPU needs two samples.
internal static class HostLoad
{
    static readonly object Gate = new();
    static DateTime sampledAt = DateTime.MinValue;
    static ulong prevIdle;
    static ulong prevTotal;
    static bool haveCpuSample;
    static string text = "CPU --  MEM --";

    public static string HeaderText()
    {
        lock (Gate)
        {
            if (DateTime.UtcNow - sampledAt < TimeSpan.FromSeconds(1) && sampledAt != DateTime.MinValue)
                return text;

            sampledAt = DateTime.UtcNow;
            var cpu = ReadCpu();
            var memory = ReadMemory();
            text = $"CPU {cpu}  MEM {memory}";
            return text;
        }
    }

    static string ReadCpu()
    {
        if (!TryCpuTimes(out var idle, out var total) || total == 0)
            return "--";

        if (!haveCpuSample || total <= prevTotal)
        {
            prevIdle = idle;
            prevTotal = total;
            haveCpuSample = true;
            return "--";
        }

        var idleDelta = idle - prevIdle;
        var totalDelta = total - prevTotal;
        prevIdle = idle;
        prevTotal = total;
        if (totalDelta == 0)
            return "--";

        var busy = 100.0 * (totalDelta - Math.Min(idleDelta, totalDelta)) / totalDelta;
        return Math.Clamp((int)Math.Round(busy), 0, 100).ToString(CultureInfo.InvariantCulture) + "%";
    }

    static string ReadMemory()
    {
        if (!TryMemory(out var used, out var total) || total == 0)
            return "--";
        return $"{FormatBytes(used)}/{FormatBytes(total)}";
    }

    static string FormatBytes(ulong bytes)
    {
        var gib = bytes / (1024.0 * 1024.0 * 1024.0);
        return gib >= 10
            ? gib.ToString("0", CultureInfo.InvariantCulture) + "G"
            : gib.ToString("0.0", CultureInfo.InvariantCulture) + "G";
    }

    static bool TryCpuTimes(out ulong idle, out ulong total)
    {
        idle = 0;
        total = 0;
        try
        {
            if (OperatingSystem.IsMacOS())
                return TryMacCpu(out idle, out total);
            if (OperatingSystem.IsLinux())
                return TryLinuxCpu(out idle, out total);
            if (OperatingSystem.IsWindows())
                return TryWindowsCpu(out idle, out total);
        }
        catch (Exception)
        {
        }

        return false;
    }

    static bool TryMemory(out ulong used, out ulong total)
    {
        used = 0;
        total = 0;
        try
        {
            if (OperatingSystem.IsMacOS())
                return TryMacMemory(out used, out total);
            if (OperatingSystem.IsLinux())
                return TryLinuxMemory(out used, out total);
            if (OperatingSystem.IsWindows())
                return TryWindowsMemory(out used, out total);
        }
        catch (Exception)
        {
        }

        return false;
    }

    static bool TryMacCpu(out ulong idle, out ulong total)
    {
        idle = 0;
        total = 0;
        var ticks = new uint[4];
        uint count = 4;
        if (HostStatistics(MachHostSelf(), 3, ticks, ref count) != 0 || count < 4)
            return false;

        var user = ticks[0];
        var system = ticks[1];
        idle = ticks[2];
        var nice = ticks[3];
        total = user + system + idle + nice;
        return true;
    }

    static bool TryMacMemory(out ulong used, out ulong total)
    {
        used = 0;
        total = 0;
        nuint size = sizeof(ulong);
        if (SysctlByName("hw.memsize", out total, ref size, IntPtr.Zero, 0) != 0 || total == 0)
            return false;

        var stats = new VmStatistics64();
        uint count = (uint)(Marshal.SizeOf<VmStatistics64>() / sizeof(int));
        if (HostStatistics64(MachHostSelf(), 4, ref stats, ref count) != 0)
            return false;
        if (HostPageSize(MachHostSelf(), out var pageSize) != 0 || pageSize == 0)
            return false;

        var available = ((ulong)stats.FreeCount + stats.InactiveCount + stats.SpeculativeCount + stats.PurgeableCount) * pageSize;
        used = total > available ? total - available : 0;
        return true;
    }

    static bool TryLinuxCpu(out ulong idle, out ulong total)
    {
        idle = 0;
        total = 0;
        var line = File.ReadLines("/proc/stat").FirstOrDefault();
        if (line is null || !line.StartsWith("cpu ", StringComparison.Ordinal))
            return false;

        var parts = line.Split(' ', StringSplitOptions.RemoveEmptyEntries);
        if (parts.Length < 5)
            return false;

        ulong sum = 0;
        for (var i = 1; i < parts.Length; i++)
        {
            if (!ulong.TryParse(parts[i], NumberStyles.Integer, CultureInfo.InvariantCulture, out var value))
                return false;
            sum += value;
            if (i is 4 or 5)
                idle += value;
        }

        total = sum;
        return total > 0;
    }

    static bool TryLinuxMemory(out ulong used, out ulong total)
    {
        used = 0;
        total = 0;
        ulong available = 0;
        foreach (var line in File.ReadLines("/proc/meminfo"))
        {
            if (TryMeminfo(line, "MemTotal:", out var totalKb))
                total = totalKb * 1024;
            else if (TryMeminfo(line, "MemAvailable:", out var availableKb))
                available = availableKb * 1024;
        }

        if (total == 0)
            return false;
        used = total > available ? total - available : 0;
        return true;
    }

    static bool TryMeminfo(string line, string key, out ulong kb)
    {
        kb = 0;
        if (!line.StartsWith(key, StringComparison.Ordinal))
            return false;
        var rest = line[key.Length..].Trim();
        var number = rest.Split(' ', StringSplitOptions.RemoveEmptyEntries)[0];
        return ulong.TryParse(number, NumberStyles.Integer, CultureInfo.InvariantCulture, out kb);
    }

    static bool TryWindowsCpu(out ulong idle, out ulong total)
    {
        idle = 0;
        total = 0;
        if (!GetSystemTimes(out var idleTime, out var kernelTime, out var userTime))
            return false;
        idle = (ulong)idleTime;
        total = (ulong)kernelTime + (ulong)userTime;
        return total > 0;
    }

    static bool TryWindowsMemory(out ulong used, out ulong total)
    {
        used = 0;
        total = 0;
        var status = new MemoryStatusEx { Length = (uint)Marshal.SizeOf<MemoryStatusEx>() };
        if (!GlobalMemoryStatusEx(ref status) || status.TotalPhys == 0)
            return false;
        total = status.TotalPhys;
        used = total > status.AvailPhys ? total - status.AvailPhys : 0;
        return true;
    }

    [StructLayout(LayoutKind.Sequential)]
    struct VmStatistics64
    {
        public uint FreeCount;
        public uint ActiveCount;
        public uint InactiveCount;
        public uint WireCount;
        public ulong ZeroFillCount;
        public ulong Reactivations;
        public ulong Pageins;
        public ulong Pageouts;
        public ulong Faults;
        public ulong CowFaults;
        public ulong Lookups;
        public ulong Hits;
        public ulong Purges;
        public uint PurgeableCount;
        public uint SpeculativeCount;
        public ulong Decompressions;
        public ulong Compressions;
        public ulong Swapins;
        public ulong Swapouts;
        public uint CompressorPageCount;
        public uint ThrottledCount;
        public uint ExternalPageCount;
        public uint InternalPageCount;
        public ulong TotalUncompressedPagesInCompressor;
    }

    [StructLayout(LayoutKind.Sequential)]
    struct MemoryStatusEx
    {
        public uint Length;
        public uint MemoryLoad;
        public ulong TotalPhys;
        public ulong AvailPhys;
        public ulong TotalPageFile;
        public ulong AvailPageFile;
        public ulong TotalVirtual;
        public ulong AvailVirtual;
        public ulong AvailExtendedVirtual;
    }

    [DllImport("libSystem.dylib", EntryPoint = "mach_host_self")]
    static extern IntPtr MachHostSelf();

    [DllImport("libSystem.dylib", EntryPoint = "host_statistics")]
    static extern int HostStatistics(IntPtr host, int flavor, uint[] info, ref uint count);

    [DllImport("libSystem.dylib", EntryPoint = "host_statistics64")]
    static extern int HostStatistics64(IntPtr host, int flavor, ref VmStatistics64 info, ref uint count);

    [DllImport("libSystem.dylib", EntryPoint = "host_page_size")]
    static extern int HostPageSize(IntPtr host, out nuint pageSize);

    [DllImport("libSystem.dylib", EntryPoint = "sysctlbyname")]
    static extern int SysctlByName(string name, out ulong value, ref nuint size, IntPtr neu, nuint newSize);

    [DllImport("kernel32.dll")]
    static extern bool GetSystemTimes(out long idleTime, out long kernelTime, out long userTime);

    [DllImport("kernel32.dll")]
    static extern bool GlobalMemoryStatusEx(ref MemoryStatusEx buffer);
}
