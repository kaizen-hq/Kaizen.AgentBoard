using System.Runtime.InteropServices;

// The shape of one terminal cell, read from the window's pixel size. Hex1b only assumes
// 10 x 20 pixels, and Ghostty cells are taller than that, so images sized from the
// assumption came out stretched.
internal static class TerminalCell
{
    static double? cached;

    // Cell height over cell width; 2.0 when the terminal does not report pixels.
    public static double Shape()
    {
        if (cached is { } known)
            return known;
        var shape = 2.0;
        try
        {
            if (TryGetWindow(out var size) && size.XPixel > 0 && size.YPixel > 0 && size.Cols > 0 && size.Rows > 0)
                shape = ((double)size.YPixel / size.Rows) / ((double)size.XPixel / size.Cols);
        }
        catch (Exception)
        {
        }

        cached = shape;
        return shape;
    }

    [StructLayout(LayoutKind.Sequential)]
    struct WinSize
    {
        public ushort Rows;
        public ushort Cols;
        public ushort XPixel;
        public ushort YPixel;
    }

    static bool TryGetWindow(out WinSize size)
    {
        size = default;
        if (OperatingSystem.IsMacOS())
        {
            const ulong TiocGWinSz = 0x40087468;
            // ioctl is variadic. On Apple arm64 a variadic argument goes on the stack, so six
            // unused register arguments push the pointer there; elsewhere it is the third argument.
            return RuntimeInformation.ProcessArchitecture == Architecture.Arm64
                ? IoctlAppleArm64(1, TiocGWinSz, 0, 0, 0, 0, 0, 0, out size) == 0
                : Ioctl(1, TiocGWinSz, out size) == 0;
        }

        if (OperatingSystem.IsLinux())
            return Ioctl(1, 0x5413, out size) == 0;
        return false;
    }

    [DllImport("libc", EntryPoint = "ioctl")]
    static extern int Ioctl(int fd, ulong request, out WinSize size);

    [DllImport("libc", EntryPoint = "ioctl")]
    static extern int IoctlAppleArm64(int fd, ulong request, long r2, long r3, long r4, long r5, long r6, long r7, out WinSize size);
}
