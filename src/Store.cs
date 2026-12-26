internal sealed class BoardStore
{
    public const int SlotCount = 12;

    public string Root { get; }

    public BoardStore(string? root = null)
    {
        Root = root ?? ResolveRoot();
        EnsureDir(Root);
        EnsureDir(EventsDir);
        EnsureDir(Path.Combine(Root, "slots"));
        EnsureDir(Path.Combine(Root, "locations"));
    }

    public string EventsDir => Path.Combine(Root, "events");
    public string SlotsPath => Path.Combine(Root, "slots", "slots.json");
    public string LocationsPath => Path.Combine(Root, "locations", "locations.json");
    public string AliasesPath => Path.Combine(Root, "aliases.json");
    public string UiPath => Path.Combine(Root, "ui.json");

    public static string ResolveRoot()
    {
        var env = Environment.GetEnvironmentVariable("BOARD_HOME");
        if (!string.IsNullOrWhiteSpace(env))
        {
            if (!Path.IsPathRooted(env))
                throw new InvalidOperationException("BOARD_HOME must be an absolute path");
            return env;
        }

        var home = Environment.GetFolderPath(Environment.SpecialFolder.UserProfile);
        if (OperatingSystem.IsMacOS())
            return Path.Combine(home, "Library", "Application Support", "board");
        if (OperatingSystem.IsWindows())
            return Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "board");
        var xdg = Environment.GetEnvironmentVariable("XDG_DATA_HOME");
        return Path.Combine(string.IsNullOrWhiteSpace(xdg) ? Path.Combine(home, ".local", "share") : xdg, "board");
    }

    // Each session's events are one NDJSON file: events/<session>.ndjson, one event on each line.
    // Every writer (hook, MCP server, emit) is a separate process, so each append holds an
    // exclusive lock on the file; POSIX does not promise that one append stays whole without it.
    public string EventFile(string sessionId) => Path.Combine(EventsDir, SafeFile(sessionId) + ".ndjson");

    static readonly TimeSpan AppendWait = TimeSpan.FromSeconds(2);

    public bool TryWriteEvent(BoardEvent ev, out string error)
    {
        error = "";
        var line = System.Text.Encoding.UTF8.GetBytes(BoardJson.SerializeLine(ev) + "\n");
        var path = EventFile(ev.SessionId);
        var until = DateTime.UtcNow + AppendWait;
        while (true)
        {
            try
            {
                AppendLocked(path, line);
                return true;
            }
            catch (IOException) when (DateTime.UtcNow < until)
            {
                // Another writer holds the lock.
                Thread.Sleep(Random.Shared.Next(2, 12));
            }
            catch (Exception ex)
            {
                error = ex.Message;
                return false;
            }
        }
    }

    static void AppendLocked(string path, byte[] line)
    {
        var options = new FileStreamOptions
        {
            Mode = FileMode.OpenOrCreate,
            Access = FileAccess.ReadWrite,
            // FileShare.None takes an exclusive advisory lock (flock) on Unix; a busy file throws IOException.
            Share = FileShare.None,
            BufferSize = 0
        };
        if (!OperatingSystem.IsWindows())
            options.UnixCreateMode = UnixFileMode.UserRead | UnixFileMode.UserWrite;

        using var file = new FileStream(path, options);
        var end = file.Length;
        if (end > 0)
        {
            // A writer that stopped part way left no line end; close that line first.
            file.Seek(end - 1, SeekOrigin.Begin);
            if (file.ReadByte() != '\n')
            {
                file.Seek(end, SeekOrigin.Begin);
                file.WriteByte((byte)'\n');
            }
        }

        file.Seek(0, SeekOrigin.End);
        file.Write(line);
        file.Flush();
    }

    // What has been read from each event file, so a refresh reads only the new lines.
    sealed class EventFileCache
    {
        public long Offset;
        public readonly List<BoardEvent> Events = [];
        public readonly List<string> Diagnostics = [];
    }

    readonly Dictionary<string, EventFileCache> eventCache = new(StringComparer.Ordinal);
    readonly object eventCacheLock = new();

    public List<BoardEvent> ReadEvents(List<string> diagnostics)
    {
        var events = new List<BoardEvent>();
        if (!Directory.Exists(EventsDir))
            return events;

        lock (eventCacheLock)
        {
            var present = new HashSet<string>(StringComparer.Ordinal);
            foreach (var path in Directory.EnumerateFiles(EventsDir, "*.ndjson", SearchOption.TopDirectoryOnly))
            {
                present.Add(path);
                if (!eventCache.TryGetValue(path, out var cache))
                    eventCache[path] = cache = new EventFileCache();
                ReadNewLines(path, cache);
                events.AddRange(cache.Events);
                diagnostics.AddRange(cache.Diagnostics);
            }

            foreach (var gone in eventCache.Keys.Where(k => !present.Contains(k)).ToList())
                eventCache.Remove(gone);
        }

        events.Sort(static (a, b) =>
        {
            var cmp = a.At.CompareTo(b.At);
            return cmp != 0 ? cmp : string.CompareOrdinal(a.EventId, b.EventId);
        });

        var seen = new HashSet<string>(StringComparer.Ordinal);
        var unique = new List<BoardEvent>();
        foreach (var ev in events)
        {
            var key = ev.SessionId + "\n" + ev.EventId;
            if (seen.Add(key))
                unique.Add(ev);
        }

        return unique;
    }

    static void ReadNewLines(string path, EventFileCache cache)
    {
        try
        {
            using var file = new FileStream(path, FileMode.Open, FileAccess.Read, FileShare.ReadWrite | FileShare.Delete);
            var length = file.Length;
            if (length < cache.Offset)
            {
                // The file was replaced or cut; read it again from the start.
                cache.Offset = 0;
                cache.Events.Clear();
                cache.Diagnostics.Clear();
            }

            if (length == cache.Offset)
                return;

            file.Seek(cache.Offset, SeekOrigin.Begin);
            var bytes = new byte[length - cache.Offset];
            file.ReadExactly(bytes);

            // Read only complete lines; a line still being written waits for the next refresh.
            var end = Array.LastIndexOf(bytes, (byte)'\n');
            if (end < 0)
                return;

            var start = 0;
            for (var i = 0; i <= end; i++)
            {
                if (bytes[i] != '\n')
                    continue;
                if (i > start)
                    ParseLine(path, System.Text.Encoding.UTF8.GetString(bytes, start, i - start), cache);
                start = i + 1;
            }

            cache.Offset += end + 1;
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
        {
            cache.Diagnostics.Add($"skip unreadable event file {path}: {ex.Message}");
        }
    }

    static void ParseLine(string path, string line, EventFileCache cache)
    {
        try
        {
            var ev = BoardJson.Deserialize<BoardEvent>(line);
            if (ev is null)
            {
                cache.Diagnostics.Add($"skip malformed report in {path}");
                return;
            }

            var problem = Protocol.Validate(ev, filling: false);
            if (problem is not null)
            {
                cache.Diagnostics.Add($"skip report in {path}: {problem}");
                return;
            }

            cache.Events.Add(Protocol.Sanitize(ev));
        }
        catch (Exception ex)
        {
            cache.Diagnostics.Add($"skip malformed report in {path}: {ex.Message}");
        }
    }

    public SlotFile ReadSlots()
    {
        try
        {
            if (File.Exists(SlotsPath))
            {
                var slots = BoardJson.Deserialize<SlotFile>(File.ReadAllText(SlotsPath)) ?? new SlotFile();
                slots.Unslotted ??= [];
                slots.Slots ??= new Dictionary<string, int>(StringComparer.Ordinal);
                return slots;
            }
        }
        catch
        {
            // Keep going with a fresh slot table if the file is unreadable.
        }

        return new SlotFile();
    }

    public void WriteSlots(SlotFile slots) => WriteAtomic(SlotsPath, BoardJson.Serialize(slots));

    public int AssignSlot(string sessionId)
    {
        var view = Replay.Build(this);
        var session = view.Sessions.Find(s => s.SessionId == sessionId);
        if (session is not null && !Replay.IsLive(session))
            return 0;
        if (session is not null && Replay.IsMemoryAgent(session))
        {
            ReleaseSlot(sessionId);
            return 0;
        }

        // A subagent starts on the list. Keep a slot only after the operator places it.
        if (session is not null && Replay.IsSubagent(session))
        {
            var placed = ReadSlots();
            if (placed.Slots.TryGetValue(sessionId, out var subSlot) && subSlot is >= 1 and <= SlotCount)
                return subSlot;
            return 0;
        }

        // New hooks or reports put a session the operator removed back into the first free slot.
        ClearUnslotted(sessionId);
        view = Replay.Build(this);
        session = view.Sessions.Find(s => s.SessionId == sessionId);
        if (session is not null && !Replay.IsLive(session))
            return 0;

        var slots = ReadSlots();
        if (slots.Slots.TryGetValue(sessionId, out var existing) && existing is >= 1 and <= SlotCount)
            return existing;
        return ReserveSlot(sessionId, slots);
    }

    public void Unslot(string sessionId)
    {
        Replay.Build(this);
        HoldOffSlot(sessionId);
    }

    public void HoldOffSlot(string sessionId)
    {
        var slots = ReadSlots();
        var changed = slots.Slots.Remove(sessionId);
        if (!slots.Unslotted.Contains(sessionId, StringComparer.Ordinal))
        {
            slots.Unslotted.Add(sessionId);
            changed = true;
        }

        if (changed)
            WriteSlots(slots);
    }

    void ReleaseSlot(string sessionId)
    {
        var slots = ReadSlots();
        if (!slots.Slots.Remove(sessionId))
            return;
        WriteSlots(slots);
    }

    void ClearUnslotted(string sessionId)
    {
        var slots = ReadSlots();
        if (slots.Unslotted.RemoveAll(id => string.Equals(id, sessionId, StringComparison.Ordinal)) == 0)
            return;
        WriteSlots(slots);
    }

    public void ReconcileSlots(IReadOnlyList<SessionState> sessions)
    {
        var slots = ReadSlots();
        var held = slots.Unslotted.ToHashSet(StringComparer.Ordinal);
        var live = sessions.Where(Replay.IsLive).ToList();
        var claimed = new HashSet<int>();
        var next = new Dictionary<string, int>(StringComparer.Ordinal);

        foreach (var session in live
            .OrderBy(s => slots.Slots.TryGetValue(s.SessionId, out var slot) ? slot : int.MaxValue)
            .ThenBy(s => s.SessionId, StringComparer.Ordinal))
        {
            if (Replay.IsMemoryAgent(session) || held.Contains(session.SessionId))
                continue;
            if (slots.Slots.TryGetValue(session.SessionId, out var slot) && slot is >= 1 and <= SlotCount && claimed.Add(slot))
                next[session.SessionId] = slot;
        }

        // A session with no stored events at all (store wiped, files removed by hand) keeps its slot,
        // so the user's placement survives until the session ends or `board prune` removes it.
        var known = sessions.Select(s => s.SessionId).ToHashSet(StringComparer.Ordinal);
        foreach (var (sessionId, slot) in slots.Slots.OrderBy(pair => pair.Value))
        {
            if (!known.Contains(sessionId) && slot is >= 1 and <= SlotCount && claimed.Add(slot))
                next[sessionId] = slot;
        }

        foreach (var session in live
            .OrderBy(s => slots.Slots.TryGetValue(s.SessionId, out var slot) ? slot : int.MaxValue)
            .ThenBy(s => s.SessionId, StringComparer.Ordinal))
        {
            if (next.ContainsKey(session.SessionId) || Replay.IsMemoryAgent(session) || Replay.IsSubagent(session) || held.Contains(session.SessionId))
                continue;
            var free = LowestFree(claimed);
            if (free == 0)
                continue;
            claimed.Add(free);
            next[session.SessionId] = free;
        }

        if (next.Count == slots.Slots.Count && next.All(pair => slots.Slots.TryGetValue(pair.Key, out var slot) && slot == pair.Value))
            return;

        slots.Slots = next;
        slots.NextSlot = 1;
        WriteSlots(slots);
    }

    int ReserveSlot(string sessionId, SlotFile slots)
    {
        var claimed = slots.Slots.Values.Where(slot => slot is >= 1 and <= SlotCount).ToHashSet();
        var free = LowestFree(claimed);
        if (free == 0)
            return 0;
        slots.Slots[sessionId] = free;
        slots.NextSlot = 1;
        WriteSlots(slots);
        return free;
    }

    static int LowestFree(HashSet<int> claimed)
    {
        for (var slot = 1; slot <= SlotCount; slot++)
        {
            if (!claimed.Contains(slot))
                return slot;
        }

        return 0;
    }

    public void MoveSession(string sessionId, int destSlot)
    {
        if (destSlot is < 1 or > SlotCount)
            return;

        var view = Replay.Build(this);
        var moving = view.Sessions.Find(s => s.SessionId == sessionId);
        if (moving is not null && Replay.IsMemoryAgent(moving))
            return;

        var slots = ReadSlots();
        slots.Unslotted.RemoveAll(id => string.Equals(id, sessionId, StringComparison.Ordinal));
        slots.Slots.TryGetValue(sessionId, out var sourceSlot);
        var occupant = slots.Slots.FirstOrDefault(pair => pair.Value == destSlot && pair.Key != sessionId).Key;
        if (occupant is not null)
        {
            if (sourceSlot is >= 1 and <= SlotCount)
                slots.Slots[occupant] = sourceSlot;
            else
                slots.Slots.Remove(occupant);
        }

        slots.Slots[sessionId] = destSlot;
        slots.NextSlot = 1;
        WriteSlots(slots);
    }

    public void Defrag()
    {
        var view = Replay.Build(this);
        var live = Replay.Live(view.Sessions)
            .Where(s => !Replay.IsMemoryAgent(s))
            .Where(s => !Replay.IsSubagent(s) || s.Slot is >= 1 and <= SlotCount)
            .OrderBy(s => s.Slot is >= 1 and <= SlotCount ? s.Slot : 100)
            .ThenBy(s => s.SessionId, StringComparer.Ordinal)
            .ToList();
        var slots = ReadSlots();
        var next = new Dictionary<string, int>(StringComparer.Ordinal);
        for (var i = 0; i < live.Count && i < SlotCount; i++)
            next[live[i].SessionId] = i + 1;
        slots.Slots = next;
        slots.Unslotted.RemoveAll(id => next.ContainsKey(id));
        slots.NextSlot = 1;
        WriteSlots(slots);
    }

    public LocationFile ReadLocations()
    {
        try
        {
            if (File.Exists(LocationsPath))
                return BoardJson.Deserialize<LocationFile>(File.ReadAllText(LocationsPath)) ?? new LocationFile();
        }
        catch
        {
        }

        return new LocationFile();
    }

    public void WriteLocations(LocationFile locations) =>
        WriteAtomic(LocationsPath, BoardJson.Serialize(locations));

    public AliasFile ReadAliases()
    {
        try
        {
            if (File.Exists(AliasesPath))
                return BoardJson.Deserialize<AliasFile>(File.ReadAllText(AliasesPath)) ?? new AliasFile();
        }
        catch
        {
        }

        return new AliasFile();
    }

    public void BindEvent(string eventId, string sessionId)
    {
        if (string.IsNullOrWhiteSpace(eventId) || string.IsNullOrWhiteSpace(sessionId))
            return;
        var aliases = ReadAliases();
        aliases.Events[eventId] = sessionId;
        WriteAtomic(AliasesPath, BoardJson.Serialize(aliases));
    }

    public UiPrefs ReadUi()
    {
        try
        {
            if (File.Exists(UiPath))
                return BoardJson.Deserialize<UiPrefs>(File.ReadAllText(UiPath)) ?? new UiPrefs();
        }
        catch
        {
        }

        return new UiPrefs();
    }

    public void WriteUi(UiPrefs prefs) => WriteAtomic(UiPath, BoardJson.Serialize(prefs));

    public static void WriteAtomic(string path, string contents)
    {
        var dir = Path.GetDirectoryName(path)!;
        EnsureDir(dir);
        var tmp = path + "." + Guid.NewGuid().ToString("n") + ".tmp";
        File.WriteAllText(tmp, contents);
        Restrict(tmp);
        File.Move(tmp, path, overwrite: true);
        Restrict(path);
    }

    public static void EnsureDir(string path)
    {
        Directory.CreateDirectory(path);
        Restrict(path);
    }

    public static void Restrict(string path)
    {
        if (OperatingSystem.IsWindows())
            return;
        try
        {
            if (Directory.Exists(path))
                File.SetUnixFileMode(path, UnixFileMode.UserRead | UnixFileMode.UserWrite | UnixFileMode.UserExecute);
            else if (File.Exists(path))
                File.SetUnixFileMode(path, UnixFileMode.UserRead | UnixFileMode.UserWrite);
        }
        catch
        {
        }
    }

    static string SafeFile(string value)
    {
        var chars = value.Select(c => char.IsLetterOrDigit(c) || c is '-' or '_' ? c : '_').ToArray();
        var name = new string(chars);
        return string.IsNullOrWhiteSpace(name) ? "unknown" : name;
    }

    static void TryDelete(string path)
    {
        try { File.Delete(path); } catch { }
    }
}
