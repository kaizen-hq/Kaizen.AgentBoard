using System.Diagnostics;
using System.Text;

internal static class BoardApp
{
    public static async Task<int> RunAsync(string[] args)
    {
        UseUtf8Stdio();
        try
        {
            if (args.Length == 0)
                return await RunDefaultAsync();

            return args[0] switch
            {
                "-h" or "--help" or "help" => Help(),
                "-v" or "--version" or "version" => Version(),
                "--columns" => await ColumnsAsync(args.Skip(1).ToArray()),
                "emit" => await EmitAsync(),
                "list" => List(args.Skip(1).ToArray()),
                "run" => RunChild(args.Skip(1).ToArray()),
                "hook" => await HookAsync(args.Skip(1).ToArray()),
                "mcp" => await McpHost.RunAsync(args.Skip(1).ToArray()),
                "jump" => Jump(args.Skip(1).ToArray()),
                "defrag" => Defrag(),
                "setup" => Setup.Run(args.Skip(1).ToArray()),
                "doctor" => Doctor.Run(args.Skip(1).ToArray()),
                "ui-capture" => await CaptureUiAsync(),
                _ => Unknown(args[0])
            };
        }
        catch (Exception ex)
        {
            Console.Error.WriteLine(ex.Message);
            return 1;
        }
    }

    static async Task<int> RunDefaultAsync()
    {
        if (Console.IsInputRedirected || Console.IsOutputRedirected)
        {
            WriteSnapshot(json: false);
            return 0;
        }

        return await Dashboard.RunAsync();
    }

    // board --columns <n>: start the dashboard with a card grid and keep it for next time.
    static async Task<int> ColumnsAsync(string[] rest)
    {
        var allowed = Dashboard.GridValues();
        if (rest.Length != 1 || !int.TryParse(rest[0], out var columns) || !allowed.Contains(columns))
        {
            Console.Error.WriteLine($"--columns takes one of: {string.Join(' ', allowed)} (0 is auto)");
            return 2;
        }

        if (Console.IsInputRedirected || Console.IsOutputRedirected)
        {
            var store = new BoardStore();
            var prefs = store.ReadUi();
            prefs.Columns = columns;
            store.WriteUi(prefs);
            WriteSnapshot(json: false);
            return 0;
        }

        return await Dashboard.RunAsync(columns);
    }

    static async Task<int> CaptureUiAsync()
    {
        var width = int.TryParse(Environment.GetEnvironmentVariable("BOARD_UI_WIDTH"), out var parsedWidth) ? parsedWidth : 110;
        var height = int.TryParse(Environment.GetEnvironmentVariable("BOARD_UI_HEIGHT"), out var parsedHeight) ? parsedHeight : 36;
        Console.WriteLine(await Dashboard.CaptureAsync(width, height));
        return 0;
    }

    static int Help()
    {
        Console.WriteLine($"""
            Agent Board {BoardVersion.Value} — monitor local agents from one terminal

            Usage:
              board                         Open the live dashboard
              board --columns <n>           Open it with n card columns: 0 (auto), 1, 2, 3, 4, 6, 12
              board --help                  Show this help
              board --version               Show the version
              board emit                    Read one JSON event from stdin
              board list [--json] [--all]   Print live sessions, or every stored session
              board run -- <command> [args] Launch a child with BOARD_SESSION_ID
              board hook <client>           Translate one Codex, Claude, or Grok hook
              board mcp [--session <id>]    Serve reporting tools over stdin/stdout
              board jump <slot>             Focus the pane for a slot
              board defrag                  Pack live sessions into the first slots
              board setup <client> [--apply]
                                            Preview or apply hook and MCP setup
              board doctor [--out <file.zip>]
                                            Pack the store and setup checks in a zip

            Environment:
              BOARD_HOME         Absolute path to an isolated store
              BOARD_SESSION_ID   Default session for emit and MCP
            """);
        return 0;
    }

    static int Version()
    {
        Console.WriteLine(BoardVersion.Value);
        return 0;
    }

    // Windows encodes a redirected console as the OEM code page and replaces
    // every glyph outside that page with '?'. Pipes and the dashboard stay UTF-8.
    static void UseUtf8Stdio()
    {
        var utf8 = new UTF8Encoding(encoderShouldEmitUTF8Identifier: false);
        try { Console.InputEncoding = utf8; } catch (Exception) { }
        try { Console.OutputEncoding = utf8; } catch (Exception) { }
    }

    static int Unknown(string command)
    {
        Console.Error.WriteLine($"unknown command '{command}'");
        Console.Error.WriteLine("Run board --help for the command list.");
        return 1;
    }

    static async Task<int> EmitAsync()
    {
        var json = await Console.In.ReadToEndAsync();
        BoardEvent? ev;
        try
        {
            ev = BoardJson.Deserialize<BoardEvent>(json);
        }
        catch (Exception ex)
        {
            Console.Error.WriteLine($"invalid JSON: {ex.Message}");
            return 1;
        }

        if (ev is null)
        {
            Console.Error.WriteLine("invalid JSON: empty event");
            return 1;
        }

        Protocol.FillMissing(ev, "emit");
        var problem = Protocol.Validate(ev, filling: false);
        if (problem is not null)
        {
            Console.Error.WriteLine(problem);
            return 1;
        }

        Protocol.Sanitize(ev);
        var store = new BoardStore();
        if (!store.TryWriteEvent(ev, out var error))
        {
            Console.Error.WriteLine(error);
            return 1;
        }

        store.AssignSlot(ev.SessionId);
        Console.WriteLine(ev.EventId);
        if (ev.Kind == "request_attention")
            Console.WriteLine(ev.Data.RequestId);
        return 0;
    }

    static int List(string[] args)
    {
        var json = args.Contains("--json");
        var all = args.Contains("--all");
        WriteSnapshot(json, all);
        return 0;
    }

    public static void WriteSnapshot(bool json, bool all = false)
    {
        var store = new BoardStore();
        var view = Replay.Build(store);
        foreach (var diagnostic in view.Diagnostics)
            Console.Error.WriteLine(diagnostic);

        var sessions = all ? view.Sessions : Replay.Live(view.Sessions);
        if (json)
        {
            var snapshot = Snapshot.From(view);
            var live = Replay.Live(view.Sessions).Select(s => s.SessionId).ToHashSet(StringComparer.Ordinal);
            snapshot.Sessions = snapshot.Sessions.Where(s => all || live.Contains(s.SessionId)).ToList();
            Console.WriteLine(BoardJson.Serialize(snapshot));
            return;
        }

        if (sessions.Count == 0)
        {
            Console.WriteLine("No sessions. Connect a client with board setup <client> or send a first report with board emit.");
            return;
        }

        foreach (var session in sessions)
        {
            var state = Replay.SnapshotState(session);
            var name = Replay.DisplayName(session);
            Console.WriteLine($"{session.Slot}\t{state}\t{name}\t{Replay.SummaryLine(session)}");
        }
    }

    static int RunChild(string[] args)
    {
        var start = 0;
        if (args.Length > 0 && args[0] == "--")
            start = 1;
        if (start >= args.Length)
        {
            Console.Error.WriteLine("board run -- <command> [args...]");
            return 1;
        }

        var sessionId = Guid.NewGuid().ToString("n");
        var psi = new ProcessStartInfo
        {
            FileName = args[start],
            UseShellExecute = false
        };
        for (var i = start + 1; i < args.Length; i++)
            psi.ArgumentList.Add(args[i]);
        psi.Environment["BOARD_SESSION_ID"] = sessionId;

        using var process = Process.Start(psi);
        if (process is null)
        {
            Console.Error.WriteLine($"could not start {args[start]}");
            return 1;
        }

        try
        {
            var store = new BoardStore();
            store.AssignSlot(sessionId);
            var locations = store.ReadLocations();
            locations.Locations[sessionId] = new SavedLocation
            {
                Host = "process",
                Pid = process.Id,
                ProcessStart = process.StartTime.ToUniversalTime()
            };
            store.WriteLocations(locations);
        }
        catch
        {
            // Destination capture is best-effort.
        }

        process.WaitForExit();
        return process.ExitCode;
    }

    static async Task<int> HookAsync(string[] args)
    {
        if (args.Length == 0)
        {
            Console.Error.WriteLine("board hook <codex|claude|grok>");
            return 0;
        }

        try
        {
            return await Hooks.RunAsync(args[0]);
        }
        catch (Exception ex)
        {
            Console.Error.WriteLine(ex.Message);
            return 0;
        }
    }

    static int Jump(string[] args)
    {
        if (args.Length == 0 || !int.TryParse(args[0], out var slot))
        {
            Console.Error.WriteLine("board jump <slot>");
            return 1;
        }

        return Navigation.JumpSlot(slot);
    }

    static int Defrag()
    {
        new BoardStore().Defrag();
        WriteSnapshot(json: false);
        return 0;
    }
}

internal static class Snapshot
{
    public static BoardSnapshot From(BoardView view)
    {
        var slots = view.Sessions.ToDictionary(s => s.SessionId, s => s.Slot, StringComparer.Ordinal);
        return new BoardSnapshot
        {
            At = DateTimeOffset.UtcNow,
            Sessions = view.Sessions.Select(session => new SnapshotSession
            {
                Slot = session.Slot,
                SessionId = session.SessionId,
                State = Replay.SnapshotState(session),
                Label = Replay.PrimaryLabel(session),
                Name = Replay.DisplayName(session),
                Client = session.Client,
                Task = session.Task,
                Project = session.Project,
                Message = session.Message,
                ParentSessionId = session.ParentSessionId,
                ParentSlot = session.ParentSessionId is not null && slots.TryGetValue(session.ParentSessionId, out var parent)
                    ? parent
                    : null,
                Progress = session.ProgressCurrent is null ? null : new SnapshotProgress
                {
                    Current = session.ProgressCurrent.Value,
                    Total = session.ProgressTotal,
                    Units = session.ProgressUnits
                },
                Requests = session.Requests.Select(r => new SnapshotRequest
                {
                    RequestId = r.RequestId,
                    Question = r.Question,
                    Recommendation = r.Recommendation,
                    Blocking = r.Blocking,
                    Earlier = r.Earlier,
                    At = r.At
                }).ToList(),
                Outcome = session.Failed ? "failed" : session.Completed ? "success" : null,
                Destination = session.Destination is null ? null : new SnapshotDestination
                {
                    Host = session.Destination.Host,
                    Device = session.Destination.Device,
                    TerminalId = session.Destination.TerminalId
                },
                LastReport = session.LastReport
            }).ToList()
        };
    }
}
