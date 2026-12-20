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

    public bool TryWriteEvent(BoardEvent ev, out string error)
    {
        error = "";
        var dir = Path.Combine(EventsDir, SafeFile(ev.SessionId));
        EnsureDir(dir);
        var path = Path.Combine(dir, SafeFile(ev.EventId) + ".json");
        if (File.Exists(path))
            return true;

        var tmp = path + "." + Guid.NewGuid().ToString("n") + ".tmp";
        try
        {
            File.WriteAllText(tmp, BoardJson.Serialize(ev));
            Restrict(tmp);
            File.Move(tmp, path, overwrite: false);
            Restrict(path);
            return true;
        }
        catch (IOException) when (File.Exists(path))
        {
            TryDelete(tmp);
            return true;
        }
        catch (Exception ex)
        {
            TryDelete(tmp);
            error = ex.Message;
            return false;
        }
    }

    public List<BoardEvent> ReadEvents(List<string> diagnostics)
    {
        var events = new List<BoardEvent>();
        if (!Directory.Exists(EventsDir))
            return events;

        foreach (var file in Directory.EnumerateFiles(EventsDir, "*.json", SearchOption.AllDirectories))
        {
            try
            {
                var ev = BoardJson.Deserialize<BoardEvent>(File.ReadAllText(file));
                if (ev is null)
                {
                    diagnostics.Add($"skip malformed report {file}");
                    continue;
                }

                var problem = Protocol.Validate(ev, filling: false);
                if (problem is not null)
                {
                    diagnostics.Add($"skip {file}: {problem}");
                    continue;
                }

                events.Add(Protocol.Sanitize(ev));
            }
            catch (Exception ex)
            {
                diagnostics.Add($"skip malformed report {file}: {ex.Message}");
            }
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

    public SlotFile ReadSlots()
    {
        try
        {
            if (File.Exists(SlotsPath))
                return BoardJson.Deserialize<SlotFile>(File.ReadAllText(SlotsPath)) ?? new SlotFile();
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

        var slots = ReadSlots();
        if (slots.Slots.TryGetValue(sessionId, out var existing) && existing is >= 1 and <= SlotCount)
            return existing;
        return ReserveSlot(sessionId, slots);
    }

    public void ReconcileSlots(IReadOnlyList<SessionState> sessions)
    {
        var slots = ReadSlots();
        var live = sessions.Where(Replay.IsLive).ToList();
        var claimed = new HashSet<int>();
        var next = new Dictionary<string, int>(StringComparer.Ordinal);

        foreach (var session in live
            .OrderBy(s => slots.Slots.TryGetValue(s.SessionId, out var slot) ? slot : int.MaxValue)
            .ThenBy(s => s.SessionId, StringComparer.Ordinal))
        {
            if (slots.Slots.TryGetValue(session.SessionId, out var slot) && slot is >= 1 and <= SlotCount && claimed.Add(slot))
                next[session.SessionId] = slot;
        }

        foreach (var session in live
            .OrderBy(s => slots.Slots.TryGetValue(s.SessionId, out var slot) ? slot : int.MaxValue)
            .ThenBy(s => s.SessionId, StringComparer.Ordinal))
        {
            if (next.ContainsKey(session.SessionId))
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

        Replay.Build(this);
        var slots = ReadSlots();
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
            .OrderBy(s => s.Slot is >= 1 and <= SlotCount ? s.Slot : 100)
            .ThenBy(s => s.SessionId, StringComparer.Ordinal)
            .ToList();
        var slots = ReadSlots();
        var next = new Dictionary<string, int>(StringComparer.Ordinal);
        for (var i = 0; i < live.Count && i < SlotCount; i++)
            next[live[i].SessionId] = i + 1;
        slots.Slots = next;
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
