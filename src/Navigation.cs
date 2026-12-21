using System.Diagnostics;

internal enum JumpOutcome
{
    Focused,
    Stale,
    Ambiguous,
    Unverified
}

internal sealed class DetectedPane
{
    public string Host { get; set; } = "ghostty";
    public string Device { get; set; } = "";
    public string Title { get; set; } = "";
    public string? TerminalId { get; set; }
    public string? WindowId { get; set; }
    public string? TabId { get; set; }
    public string? WorkingDirectory { get; set; }
    public int Pid { get; set; }
}

internal static class Navigation
{
    // J and L talk to Ghostty. A pane file stands in for Ghostty in tests.
    public static bool HasGhostty =>
        Environment.GetEnvironmentVariable("BOARD_PANES_FILE") is { Length: > 0 }
        || OperatingSystem.IsMacOS();

    public static List<DetectedPane> Discover()
    {
        // Tests and live checks can supply panes in the osascript line format instead of asking Ghostty.
        if (Environment.GetEnvironmentVariable("BOARD_PANES_FILE") is { Length: > 0 } fake)
            return ParsePanes(File.Exists(fake) ? File.ReadAllText(fake) : "");

        if (!OperatingSystem.IsMacOS())
            return [];

        try
        {
            var script = """
                tell application "Ghostty"
                  set out to ""
                  repeat with w in windows
                    set wid to id of w as text
                    repeat with t in tabs of w
                      set tabId to id of t as text
                      repeat with term in terminals of t
                        set termId to id of term as text
                        set termName to name of term as text
                        set termCwd to ""
                        set termPid to "0"
                        set termTty to termId
                        try
                          set termCwd to working directory of term as text
                        end try
                        try
                          set termPid to pid of term as text
                        end try
                        try
                          set termTty to tty of term as text
                        end try
                        set out to out & wid & "||" & tabId & "||" & termId & "||" & termName & "||" & termCwd & "||" & termPid & "||" & termTty & linefeed
                      end repeat
                    end repeat
                  end repeat
                  return out
                end tell
                """;
            return ParsePanes(Osascript(script));
        }
        catch
        {
            return [];
        }
    }

    // One pane per line: window||tab||terminal||title||cwd||pid||tty.
    public static List<DetectedPane> ParsePanes(string output)
    {
        var panes = new List<DetectedPane>();
        foreach (var line in output.Split(['\n', '\r'], StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries))
        {
            var parts = line.Split("||");
            if (parts.Length < 3)
                continue;
            panes.Add(new DetectedPane
            {
                WindowId = parts[0],
                TabId = parts[1],
                TerminalId = parts[2],
                Title = parts.Length > 3 ? parts[3] : parts[2],
                WorkingDirectory = parts.Length > 4 ? parts[4] : null,
                Pid = parts.Length > 5 && int.TryParse(parts[5], out var pid) ? pid : 0,
                Device = parts.Length > 6 && !string.IsNullOrWhiteSpace(parts[6]) ? parts[6] : parts[2]
            });
        }

        return panes;
    }

    public static int JumpSlot(int slot)
    {
        var store = new BoardStore();
        var view = Replay.Build(store);
        var session = view.Sessions.FirstOrDefault(s => s.Slot == slot);
        if (session is null)
        {
            Console.Error.WriteLine($"no session in slot {slot}");
            return 1;
        }

        return JumpSession(session);
    }

    public static int JumpSession(SessionState session)
    {
        var outcome = TryJump(session);
        switch (outcome)
        {
            case JumpOutcome.Focused:
                Console.WriteLine($"focused slot {session.Slot}");
                return 0;
            case JumpOutcome.Stale:
                Console.Error.WriteLine("Board declined the stale destination and left the request open.");
                return 1;
            case JumpOutcome.Ambiguous:
                Console.Error.WriteLine("several Ghostty panes match this session. Choose one in the dashboard picker.");
                return 1;
            default:
                Console.Error.WriteLine("Board cannot verify a unique pane. Switch to the agent terminal manually.");
                return 1;
        }
    }

    public static JumpOutcome TryJump(SessionState session)
    {
        var panes = Discover();
        if (session.Destination is { Host: "ghostty", TerminalId: { } terminalId })
        {
            var live = panes.FirstOrDefault(p => p.TerminalId == terminalId);
            if (live is null)
                return JumpOutcome.Stale;

            if (session.Destination.Pid is int savedPid && savedPid > 0 && live.Pid > 0 && live.Pid != savedPid)
                return JumpOutcome.Stale;

            if (DestinationMatches(session, live) && FocusGhostty(terminalId))
                return JumpOutcome.Focused;
        }

        var matches = MatchPanes(session, panes);
        if (matches.Count == 1 && matches[0].TerminalId is { } id && FocusGhostty(id))
            return JumpOutcome.Focused;

        return matches.Count > 1 ? JumpOutcome.Ambiguous : JumpOutcome.Unverified;
    }

    // Picker order: the panes that match the session come first, each group in discovery order.
    public static (List<DetectedPane> Panes, int Matches) PickerOrder(SessionState session, List<DetectedPane> panes)
    {
        var matches = MatchPanes(session, panes);
        return ([.. matches, .. panes.Where(p => !matches.Contains(p))], matches.Count);
    }

    public static bool DestinationMatches(SessionState session, DetectedPane pane) =>
        MatchPanes(session, [pane]).Count == 1;

    public static List<DetectedPane> MatchPanes(SessionState session, List<DetectedPane> panes)
    {
        var byId = panes.Where(p =>
            !string.IsNullOrWhiteSpace(session.SessionId) &&
            p.Title.Contains(session.SessionId, StringComparison.Ordinal)).ToList();
        if (byId.Count > 0)
            return byId;

        var name = Replay.DisplayName(session);
        if (string.IsNullOrWhiteSpace(name) || name == session.SessionId || name == session.Project || name == session.Client)
            return [];

        return panes.Where(p => TitleContainsName(p.Title, name)).ToList();
    }

    static bool TitleContainsName(string title, string name)
    {
        if (title.StartsWith(name, StringComparison.Ordinal))
            return true;
        var index = title.IndexOf(name, StringComparison.Ordinal);
        if (index < 0)
            return false;
        var before = index == 0 || !char.IsLetterOrDigit(title[index - 1]);
        var afterIndex = index + name.Length;
        var after = afterIndex >= title.Length || !char.IsLetterOrDigit(title[afterIndex]);
        return before && after;
    }

    public static bool FocusGhostty(string terminalId)
    {
        if (!OperatingSystem.IsMacOS())
            return false;
        try
        {
            var before = Discover();
            if (!before.Any(p => p.TerminalId == terminalId))
                return false;

            var script = $"""
                tell application "Ghostty"
                  focus (terminal id "{Escape(terminalId)}")
                  return "ok"
                end tell
                """;
            if (!Osascript(script).Contains("ok", StringComparison.Ordinal))
                return false;

            var focused = Osascript("""
                tell application "Ghostty"
                  return id of focused terminal of selected tab of front window
                end tell
                """);
            return string.Equals(focused, terminalId, StringComparison.Ordinal);
        }
        catch
        {
            return false;
        }
    }

    public static bool Link(string sessionId, DetectedPane pane)
    {
        var live = Discover().FirstOrDefault(p => p.TerminalId == pane.TerminalId);
        if (live is null)
            return false;
        var store = new BoardStore();
        var locations = store.ReadLocations();
        locations.Locations[sessionId] = new SavedLocation
        {
            Host = "ghostty",
            Device = live.Device,
            TerminalId = live.TerminalId,
            Pid = live.Pid,
            Title = null
        };
        store.WriteLocations(locations);
        return true;
    }

    public static bool Unlink(string sessionId)
    {
        var store = new BoardStore();
        var locations = store.ReadLocations();
        var removed = locations.Locations.Remove(sessionId);
        store.WriteLocations(locations);
        return removed;
    }

    static string Osascript(string script)
    {
        // Redirect all three streams. A child that inherits the terminal makes .NET reconfigure
        // the terminal around it, and the dashboard then stops receiving keys.
        var psi = new ProcessStartInfo
        {
            FileName = "osascript",
            RedirectStandardInput = true,
            RedirectStandardOutput = true,
            RedirectStandardError = true,
            UseShellExecute = false
        };
        psi.ArgumentList.Add("-e");
        psi.ArgumentList.Add(script);
        using var process = Process.Start(psi) ?? throw new InvalidOperationException("osascript failed");
        process.StandardInput.Close();
        var outputTask = process.StandardOutput.ReadToEndAsync();
        var errorTask = process.StandardError.ReadToEndAsync();
        if (!process.WaitForExit(TimeSpan.FromSeconds(10)))
        {
            // Ghostty or an Automation prompt did not answer; do not hold the dashboard.
            try { process.Kill(entireProcessTree: true); } catch { }
            throw new InvalidOperationException("Ghostty did not answer within 10 seconds");
        }

        var output = outputTask.GetAwaiter().GetResult();
        var error = errorTask.GetAwaiter().GetResult();
        if (process.ExitCode != 0 && string.IsNullOrWhiteSpace(output))
            throw new InvalidOperationException(string.IsNullOrWhiteSpace(error) ? "osascript failed" : error.Trim());
        return output.Trim();
    }

    static string Escape(string value) => value.Replace("\\", "\\\\").Replace("\"", "\\\"");
}
