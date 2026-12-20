using System.Diagnostics;

internal sealed class DetectedPane
{
    public string Host { get; set; } = "ghostty";
    public string Device { get; set; } = "";
    public string Title { get; set; } = "";
    public string? TerminalId { get; set; }
    public int Pid { get; set; }
}

internal static class Navigation
{
    public static List<DetectedPane> Discover()
    {
        var panes = new List<DetectedPane>();
        if (!OperatingSystem.IsMacOS())
            return panes;

        try
        {
            var script = """
                tell application "System Events"
                  if not (exists process "Ghostty") then return ""
                end tell
                tell application "Ghostty"
                  set out to ""
                  repeat with w in windows
                    repeat with t in tabs of w
                      try
                        set out to out & (id of t as text) & tab & (name of t as text) & linefeed
                      end try
                    end repeat
                  end repeat
                  return out
                end tell
                """;
            var output = Osascript(script);
            foreach (var line in output.Split('\n', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries))
            {
                var parts = line.Split('\t');
                panes.Add(new DetectedPane
                {
                    TerminalId = parts[0],
                    Title = parts.Length > 1 ? parts[1] : parts[0],
                    Device = parts[0]
                });
            }
        }
        catch
        {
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
        if (session.Destination is { Host: "ghostty", TerminalId: { } terminalId })
        {
            if (FocusGhostty(terminalId))
            {
                Console.WriteLine($"focused slot {session.Slot}");
                return 0;
            }
        }

        var panes = Discover();
        var name = session.Name ?? session.Task;
        if (!string.IsNullOrWhiteSpace(name))
        {
            var matches = panes.Where(p => p.Title.StartsWith(name, StringComparison.Ordinal)).ToList();
            if (matches.Count == 1 && matches[0].TerminalId is { } id && FocusGhostty(id))
            {
                Console.WriteLine($"focused slot {session.Slot}");
                return 0;
            }

            if (matches.Count > 1)
            {
                Console.Error.WriteLine("several Ghostty panes match this session. Choose one in the dashboard picker.");
                return 1;
            }
        }

        Console.Error.WriteLine("Board cannot verify a unique pane. Switch to the agent terminal manually.");
        return 1;
    }

    public static bool FocusGhostty(string terminalId)
    {
        if (!OperatingSystem.IsMacOS())
            return false;
        try
        {
            var script = $"""
                tell application "Ghostty"
                  repeat with w in windows
                    repeat with t in tabs of w
                      if (id of t as text) is "{Escape(terminalId)}" then
                        activate
                        set index of w to 1
                        return "ok"
                      end if
                    end repeat
                  end repeat
                end tell
                return ""
                """;
            return Osascript(script).Contains("ok", StringComparison.Ordinal);
        }
        catch
        {
            return false;
        }
    }

    public static bool Link(string sessionId, DetectedPane pane)
    {
        var live = Discover();
        if (!live.Any(p => p.TerminalId == pane.TerminalId && p.Title == pane.Title))
            return false;
        var store = new BoardStore();
        var locations = store.ReadLocations();
        locations.Locations[sessionId] = new SavedLocation
        {
            Host = "ghostty",
            Device = pane.Device,
            TerminalId = pane.TerminalId,
            Title = null
        };
        store.WriteLocations(locations);
        return true;
    }

    static string Osascript(string script)
    {
        var psi = new ProcessStartInfo
        {
            FileName = "osascript",
            RedirectStandardOutput = true,
            RedirectStandardError = true,
            UseShellExecute = false
        };
        psi.ArgumentList.Add("-e");
        psi.ArgumentList.Add(script);
        using var process = Process.Start(psi) ?? throw new InvalidOperationException("osascript failed");
        var output = process.StandardOutput.ReadToEnd();
        process.WaitForExit();
        return output.Trim();
    }

    static string Escape(string value) => value.Replace("\\", "\\\\").Replace("\"", "\\\"");
}
