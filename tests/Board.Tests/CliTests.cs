using System.Diagnostics;
using System.Text;
using System.Text.Json;
using Xunit;

namespace Board.Tests;

public class CliTests
{
    [Fact]
    public void Help_lists_commands()
    {
        var result = Run("--help");
        Assert.Equal(0, result.ExitCode);
        Assert.Contains("board emit", result.Stdout);
        Assert.Contains("board mcp", result.Stdout);
        Assert.Contains("board --version", result.Stdout);
        Assert.DoesNotContain("board discover", result.Stdout);
    }

    [Fact]
    public void Version_prints_the_current_version()
    {
        var result = Run("--version");
        Assert.Equal(0, result.ExitCode);
        Assert.Equal(CurrentVersion(), result.Stdout.Trim());
    }

    [Fact]
    public void Discover_is_not_a_command()
    {
        var result = Run("discover");
        Assert.NotEqual(0, result.ExitCode);
        Assert.Contains("unknown command", result.Stderr);
    }

    static Dictionary<string, string> Ui(int columns, int width, int height, params (string Key, string Value)[] more)
    {
        var env = new Dictionary<string, string>
        {
            ["BOARD_UI_COLUMNS"] = columns.ToString(),
            ["BOARD_UI_WIDTH"] = width.ToString(),
            ["BOARD_UI_HEIGHT"] = height.ToString()
        };
        foreach (var (key, value) in more)
            env[key] = value;
        return env;
    }

    // Width and height of the first card whose top border holds the text.
    static (int Width, int Height) CardBox(string screen, string title)
    {
        var lines = screen.Replace("\r", "").Split('\n');
        var y = Array.FindIndex(lines, l => l.Contains(title, StringComparison.Ordinal));
        Assert.True(y >= 0, $"no card {title}");
        var at = lines[y].IndexOf(title, StringComparison.Ordinal);
        var x = Math.Max(lines[y].LastIndexOf('┌', at), lines[y].LastIndexOf('╔', at));
        var width = lines[y].IndexOfAny(['┐', '╗'], x) - x + 1;
        var bottom = y + 1;
        while (bottom < lines.Length && (x >= lines[bottom].Length || lines[bottom][x] is not ('└' or '╚')))
            bottom++;
        return (width, bottom - y + 1);
    }

    static void SeedGrid(TempHome home)
    {
        Emit(home, """{"sessionId":"g","eventId":"1","at":"2026-12-20T10:00:00Z","kind":"check_in","data":{"task":"Ship the card grid","name":"Grok Diesel","client":"grok","project":"agent-build"}}""");
        Emit(home, """{"sessionId":"g","eventId":"2","at":"2026-12-20T10:00:01Z","kind":"update_status","data":{"message":"Measuring cards"}}""");
        Emit(home, """{"sessionId":"c","eventId":"3","at":"2026-12-20T10:00:02Z","kind":"check_in","data":{"task":"Review","name":"Mary had a Lamb","client":"codex"}}""");
        Emit(home, """{"sessionId":"c","eventId":"4","at":"2026-12-20T10:00:03Z","kind":"set_progress","data":{"current":2,"total":4,"units":"files"}}""");
        Emit(home, """{"sessionId":"c","eventId":"5","at":"2026-12-20T10:00:04Z","kind":"request_attention","data":{"question":"Should the grid keep the column count when the window is too narrow for it, or scroll sideways?","blocking":true,"requestId":"r1"}}""");
    }

    [Fact]
    public void Auto_grid_flows_seven_row_cards_that_show_the_task_and_the_status()
    {
        using var home = new TempHome();
        SeedGrid(home);
        var frame = Run("ui-capture", home.BoardHome, env: Ui(0, 110, 36));
        Assert.Equal(0, frame.ExitCode);
        Assert.Contains("cards · stable · auto", frame.Stdout);
        Assert.Contains("Ship the card grid", frame.Stdout);
        Assert.Contains("Measuring cards", frame.Stdout);
        Assert.Equal((34, 7), CardBox(frame.Stdout, "▸ 1"));
        var header = frame.Stdout.Replace("\r", "").Split('\n')[0];
        Assert.Contains("CPU ", header);
        Assert.Contains("MEM ", header);
        Assert.True(header.IndexOf("CPU ", StringComparison.Ordinal) > header.IndexOf("cards · stable", StringComparison.Ordinal));
        Assert.StartsWith(" ", header);
        Assert.EndsWith(" ", header);
    }

    [Fact]
    public void Fixed_grid_grows_equal_cards_to_fill_the_screen()
    {
        using var home = new TempHome();
        SeedGrid(home);
        var frame = Run("ui-capture", home.BoardHome, env: Ui(4, 200, 50));
        Assert.Equal(0, frame.ExitCode);
        Assert.Contains("4×3", frame.Stdout);
        var first = CardBox(frame.Stdout, "▸ 1");
        Assert.True(first.Width > 34 && first.Height > 7, $"card {first}");
        Assert.Equal(first, CardBox(frame.Stdout, "  12 [=]"));
        var row = frame.Stdout.Replace("\r", "").Split('\n').First(l => l.Contains("▸ 1", StringComparison.Ordinal));
        Assert.Equal(4, row.Count(c => c is '┌' or '╔'));
        // A taller card shows the progress bar and the rest of a long question.
        Assert.Contains("2/4 files", frame.Stdout);
        Assert.Contains("[█", frame.Stdout);
        Assert.Contains("sideways?", frame.Stdout);
    }

    [Fact]
    public void One_column_grid_keeps_its_maximum_width_and_scrolls_to_the_selection()
    {
        using var home = new TempHome();
        SeedGrid(home);
        var frame = Run("ui-capture", home.BoardHome, env: Ui(1, 200, 36, ("BOARD_UI_DOWN", "8")));
        Assert.Equal(0, frame.ExitCode);
        Assert.Contains("1×12", frame.Stdout);
        Assert.Equal(72, CardBox(frame.Stdout, "▸ 9").Width);
        Assert.DoesNotContain("Grok Diesel", frame.Stdout);
        Assert.Contains("▉", frame.Stdout);
    }

    [Fact]
    public void Requested_grid_shrinks_its_cards_to_fit_before_it_scrolls()
    {
        using var home = new TempHome();
        SeedGrid(home);
        // One pane of a split Ghostty window: 4 columns of 34 do not fit in 123, but smaller cards do.
        var frame = Run("ui-capture", home.BoardHome, env: Ui(4, 123, 40));
        Assert.Equal(0, frame.ExitCode);
        Assert.Contains("4×3", frame.Stdout);
        var card = CardBox(frame.Stdout, "▸ 1");
        Assert.True(card.Width < 34, $"card {card}");
        Assert.Equal(card, CardBox(frame.Stdout, "  12 [=]"));
        Assert.DoesNotContain("■", frame.Stdout);
        Assert.DoesNotContain("▉", frame.Stdout);

        // Six columns by two rows in a short window: short cards keep the name and the state.
        var low = Run("ui-capture", home.BoardHome, env: Ui(6, 160, 14));
        Assert.Equal(0, low.ExitCode);
        Assert.Contains("Grok Diesel", low.Stdout);
        Assert.Contains("12 [=]", low.Stdout);
        Assert.DoesNotContain("▉", low.Stdout);

        // Twelve columns in 160: narrow cards show the slot and the state symbol only.
        var narrow = Run("ui-capture", home.BoardHome, env: Ui(12, 160, 30));
        Assert.Equal(0, narrow.ExitCode);
        Assert.Contains("12×1", narrow.Stdout);
        Assert.DoesNotContain("■", narrow.Stdout);
        Assert.Contains("▸ 1 ○ ", narrow.Stdout);
        Assert.Contains(" 12 · ", narrow.Stdout);
        Assert.DoesNotContain("WORKING", narrow.Stdout.Split('\n')[1]);
    }

    [Fact]
    public void Grid_wider_than_the_window_scrolls_sideways_and_does_not_shrink()
    {
        using var home = new TempHome();
        SeedGrid(home);
        var frame = Run("ui-capture", home.BoardHome, env: Ui(12, 110, 36, ("BOARD_UI_SELECT", "9")));
        Assert.Equal(0, frame.ExitCode);
        Assert.Contains("12×1", frame.Stdout);
        Assert.Contains("▸ 9", frame.Stdout);
        Assert.DoesNotContain("Grok Diesel", frame.Stdout);
        Assert.Contains("■", frame.Stdout);
    }

    [Fact]
    public void G_steps_through_the_balanced_grids()
    {
        using var home = new TempHome();
        SeedGrid(home);
        var frame = Run("ui-capture", home.BoardHome, env: Ui(0, 200, 50, ("BOARD_UI_GRID_KEYS", "3")));
        Assert.Equal(0, frame.ExitCode);
        Assert.Contains("cards · stable · 3×4", frame.Stdout);
        Assert.Contains("[G] grid", frame.Stdout);
    }

    [Fact]
    public void Columns_option_accepts_only_balanced_grids_and_saves_the_choice()
    {
        using var home = new TempHome();
        var bad = Run("--columns 5", home.BoardHome);
        Assert.Equal(2, bad.ExitCode);
        Assert.Contains("0 1 2 3 4 6 12", bad.Stderr);

        var good = Run("--columns 4", home.BoardHome);
        Assert.Equal(0, good.ExitCode);
        using var ui = JsonDocument.Parse(File.ReadAllText(Path.Combine(home.BoardHome, "ui.json")));
        Assert.Equal(4, ui.RootElement.GetProperty("columns").GetInt32());
    }

    [Fact]
    public void Events_are_one_ndjson_line_each_in_one_owner_only_file_per_session()
    {
        using var home = new TempHome();
        Emit(home, """{"sessionId":"s/1","eventId":"a","at":"2026-12-20T10:00:00Z","kind":"check_in","data":{"task":"one\ntwo","name":"Grok Diesel","client":"grok"}}""");
        Emit(home, """{"sessionId":"s/1","eventId":"b","at":"2026-12-20T10:00:01Z","kind":"turn.started","data":{"turnId":"t1"}}""");
        Emit(home, """{"sessionId":"s/2","eventId":"a","at":"2026-12-20T10:00:02Z","kind":"turn.started","data":{"client":"claude","turnId":"t1"}}""");

        var events = Path.Combine(home.BoardHome, "events");
        var files = Directory.GetFiles(events, "*", SearchOption.AllDirectories).Select(Path.GetFileName).Order().ToArray();
        Assert.Equal(new[] { "s_1.ndjson", "s_2.ndjson" }, files!);
        var lines = File.ReadAllLines(Path.Combine(events, "s_1.ndjson"));
        Assert.Equal(2, lines.Length);
        Assert.All(lines, line => Assert.Equal("s/1", JsonDocument.Parse(line).RootElement.GetProperty("sessionId").GetString()));
        Assert.EndsWith("\n", File.ReadAllText(Path.Combine(events, "s_1.ndjson")));
        if (!OperatingSystem.IsWindows())
            Assert.Equal(UnixFileMode.UserRead | UnixFileMode.UserWrite, File.GetUnixFileMode(Path.Combine(events, "s_1.ndjson")));
        Assert.Equal("stale", StateOf(home, "s/1"));
    }

    [Fact]
    public void Concurrent_emits_into_one_session_keep_every_line_whole()
    {
        using var home = new TempHome();
        Emit(home, """{"sessionId":"busy","eventId":"start","at":"2026-12-20T10:00:00Z","kind":"session.started","data":{"client":"grok"}}""");

        const int writers = 40;
        var runs = Enumerable.Range(0, writers).Select(i => Task.Run(() => Run(
            "emit", home.BoardHome,
            stdin: "{\"sessionId\":\"busy\",\"eventId\":\"e" + i + "\",\"at\":\"2026-12-20T10:00:01Z\",\"kind\":\"update_status\",\"data\":{\"message\":\"" + new string('x', 2000 + i) + "\"}}",
            noBuild: true))).ToArray();
        Task.WaitAll(runs);
        Assert.All(runs, r => Assert.Equal(0, r.Result.ExitCode));

        var lines = File.ReadAllLines(Path.Combine(home.BoardHome, "events", "busy.ndjson"));
        Assert.Equal(writers + 1, lines.Length);
        var ids = lines.Select(line => JsonDocument.Parse(line).RootElement.GetProperty("eventId").GetString()).ToHashSet();
        Assert.Equal(writers + 1, ids.Count);
    }

    [Fact]
    public void A_cut_off_last_line_is_skipped_and_the_next_event_starts_a_new_line()
    {
        using var home = new TempHome();
        Emit(home, """{"sessionId":"cut","eventId":"1","at":"2026-12-20T10:00:00Z","kind":"check_in","data":{"task":"t","name":"Cut Session","client":"codex"}}""");
        var file = Path.Combine(home.BoardHome, "events", "cut.ndjson");
        File.AppendAllText(file, "{\"sessionId\":\"cut\",\"eventId\":\"2\",\"ki");
        Emit(home, """{"sessionId":"cut","eventId":"3","at":"2026-12-20T10:00:02Z","kind":"turn.started","data":{"turnId":"t1"}}""");

        var lines = File.ReadAllLines(file);
        Assert.Equal(3, lines.Length);
        Assert.StartsWith("{\"sessionId\":\"cut\",\"eventId\":\"2\",\"ki", lines[1]);
        Assert.Equal("stale", StateOf(home, "cut"));
    }

    [Fact]
    public void A_repeated_event_id_counts_once()
    {
        using var home = new TempHome();
        const string ev = """{"sessionId":"dup","eventId":"same","at":"2026-12-20T10:00:00Z","kind":"request_attention","data":{"client":"grok","question":"Ship it?","blocking":true,"requestId":"r1"}}""";
        Emit(home, ev);
        Emit(home, ev);
        var json = Run("list --json", home.BoardHome);
        using var doc = JsonDocument.Parse(json.Stdout);
        var session = doc.RootElement.GetProperty("sessions").EnumerateArray().Single(s => s.GetProperty("sessionId").GetString() == "dup");
        Assert.Equal(1, session.GetProperty("requests").GetArrayLength());
    }

    [Fact]
    public void Splash_runs_self_test_then_high_score_lines_then_hands_off_to_cards()
    {
        using var home = new TempHome();
        Emit(home, """{"sessionId":"a","eventId":"a1","kind":"check_in","data":{"task":"watch","name":"Grok Diesel","client":"grok"}}""");
        Emit(home, """{"sessionId":"b","eventId":"b1","kind":"check_in","data":{"task":"build","name":"John Ram","client":"claude"}}""");

        CliResult Frame(int ms, string? width = null)
        {
            var env = new Dictionary<string, string> { ["BOARD_UI_SPLASH"] = "1", ["BOARD_UI_SPLASH_AT"] = ms.ToString() };
            if (width is not null)
                env["BOARD_UI_WIDTH"] = width;
            var frame = Run("ui-capture", home.BoardHome, env: env);
            Assert.Equal(0, frame.ExitCode);
            return frame;
        }

        var early = Frame(1000);
        Assert.Contains("█████", early.Stdout);
        Assert.Contains("PRESS ANY KEY", early.Stdout);
        Assert.DoesNotContain("SELF TEST", early.Stdout);

        var roster = Frame(4000);
        Assert.Contains("SELF TEST   MEMORY ...... OK", roster.Stdout);
        Assert.Contains("HOOKS ....... OK", roster.Stdout);
        Assert.Contains("STORE ....... OK", roster.Stdout);
        Assert.Contains("FOUND 2 AGENTS", roster.Stdout);
        Assert.Contains("GROK DIESEL ....", roster.Stdout);
        Assert.Contains("JOHN RAM ....", roster.Stdout);

        // The roster turns into cards where the list was, under the self test.
        var morph = Frame(7000);
        Assert.Contains("SELF TEST", morph.Stdout);
        Assert.Contains("Grok Diesel", morph.Stdout);
        Assert.DoesNotContain("need you", morph.Stdout);
        Assert.DoesNotContain("GROK DIESEL ....", morph.Stdout);

        // Then the splash scrolls up until the cards are one row from the top; the header bar
        // only appears when the board takes over.
        var handoff = Frame(12000);
        Assert.Contains("Grok Diesel", handoff.Stdout);
        Assert.Contains("John Ram", handoff.Stdout);
        Assert.Contains("· EMPTY", handoff.Stdout);
        Assert.DoesNotContain("SELF TEST", handoff.Stdout);
        Assert.DoesNotContain("need you", handoff.Stdout);
        var lines = handoff.Stdout.Replace("\r", "").Split('\n');
        Assert.Equal("", lines[0].Trim());
        Assert.StartsWith("┌", lines[1]);

        var narrow = Frame(4000, "40");
        Assert.Contains("AGENT BOARD", narrow.Stdout);
        Assert.Contains("GROK DIESEL", narrow.Stdout);
        Assert.DoesNotContain("█████", narrow.Stdout);

        var full = Run("ui-capture", home.BoardHome, env: new Dictionary<string, string> { ["BOARD_UI_SPLASH"] = "1" });
        Assert.Equal(0, full.ExitCode);
        Assert.Contains("[?] help", full.Stdout);
        Assert.Contains("Grok Diesel", full.Stdout);
    }

    [Fact]
    public void Splash_on_an_empty_board_says_no_agents_found()
    {
        using var home = new TempHome();
        var frame = Run("ui-capture", home.BoardHome, env: new Dictionary<string, string> { ["BOARD_UI_SPLASH"] = "1", ["BOARD_UI_SPLASH_AT"] = "5000" });
        Assert.Equal(0, frame.ExitCode);
        Assert.Contains("NO AGENTS FOUND", frame.Stdout);
        Assert.Contains("board setup grok", frame.Stdout);
    }

    [Fact]
    public void Dashboard_capture_shows_stable_cards_and_card_state()
    {
        using var home = new TempHome();
        Emit(home, """{"sessionId":"a","eventId":"a1","kind":"check_in","data":{"task":"watch","name":"Grok Diesel","client":"grok"}}""");
        Emit(home, """{"sessionId":"a","eventId":"a2","kind":"request_attention","data":{"question":"Need a decision?","blocking":true,"requestId":"q1"}}""");
        Emit(home, """{"sessionId":"b","eventId":"b1","kind":"turn.started","data":{"client":"claude","turnId":"t1"}}""");

        var capture = Run("ui-capture", home.BoardHome);
        Assert.Equal(0, capture.ExitCode);
        Assert.Contains("AGENT BOARD", capture.Stdout);
        Assert.DoesNotContain("NEEDS YOU  →", capture.Stdout);
        Assert.Contains("BLOCKED", capture.Stdout);
        Assert.Contains("Grok Diesel", capture.Stdout);
        Assert.Contains("WORKING", capture.Stdout);
        Assert.Contains("EMPTY", capture.Stdout);
        Assert.Contains("cards · stable", capture.Stdout);
        AssertJumpKeys(capture.Stdout, offered: OperatingSystem.IsMacOS());
        Assert.Contains("[?] help", capture.Stdout);
        Assert.DoesNotContain("K·", capture.Stdout);
        Assert.Contains("10 [0]", capture.Stdout);
        Assert.Contains("11 [-]", capture.Stdout);
        Assert.Contains("12 [=]", capture.Stdout);
        Assert.Contains("! BLOCKED", capture.Stdout);
        Assert.Contains("● WORKING", capture.Stdout);
        Assert.Contains(" WORKING ", capture.Stdout);
        Assert.Contains(" EMPTY ", capture.Stdout);

        var clicked = Run("ui-capture", home.BoardHome, env: new Dictionary<string, string> { ["BOARD_UI_CLICK"] = "3" });
        Assert.Equal(0, clicked.ExitCode);
        Assert.Contains("▸ 3", clicked.Stdout);

        var details = Run("ui-capture", home.BoardHome, env: new Dictionary<string, string> { ["BOARD_UI_DETAILS"] = "1" });
        Assert.Equal(0, details.ExitCode);
        Assert.Contains("details", details.Stdout);

        var place = Run("ui-capture", home.BoardHome, env: new Dictionary<string, string> { ["BOARD_UI_PLACE_ESC"] = "1" });
        Assert.Equal(0, place.ExitCode);
        AssertJumpKeys(place.Stdout, offered: OperatingSystem.IsMacOS());
        Assert.DoesNotContain("place in slot", place.Stdout);

        var down = Run("ui-capture", home.BoardHome, env: new Dictionary<string, string> { ["BOARD_UI_DOWN"] = "1" });
        Assert.Equal(0, down.ExitCode);
        Assert.Contains("▸ 4", down.Stdout);

        var help = Run("ui-capture", home.BoardHome, env: new Dictionary<string, string> { ["BOARD_UI_HELP"] = "1" });
        Assert.Equal(0, help.ExitCode);
        Assert.Contains("KAIZEN.IO", help.Stdout);
        Assert.Contains("© 2026 Kaizenio, Inc.", help.Stdout);
        Assert.Contains("never types into an agent pane", help.Stdout);
        Assert.Contains(CurrentVersion(), help.Stdout);
        var helpLines = help.Stdout.Replace("\r", "").Split('\n');
        Assert.StartsWith(" AGENT BOARD " + CurrentVersion(), helpLines[0]);
        Assert.Contains("CPU ", helpLines[0]);
        Assert.EndsWith(" ", helpLines[0]);
        Assert.Equal("", helpLines[1].Trim());
        Assert.StartsWith("  ", helpLines[2]);

        var helpEsc = Run("ui-capture", home.BoardHome, env: new Dictionary<string, string>
        {
            ["BOARD_UI_HELP"] = "1",
            ["BOARD_UI_HELP_ESC"] = "1"
        });
        Assert.Equal(0, helpEsc.ExitCode);
        Assert.Contains("[?] help", helpEsc.Stdout);
        Assert.DoesNotContain("Kaizenio, Inc.", helpEsc.Stdout);

        var narrow = Run("ui-capture", home.BoardHome, env: new Dictionary<string, string> { ["BOARD_UI_WIDTH"] = "70" });
        Assert.Equal(0, narrow.ExitCode);
        AssertJumpKeys(narrow.Stdout, offered: OperatingSystem.IsMacOS());
        Assert.Contains("[Q] quit", narrow.Stdout);
        Assert.Contains("[?] help", narrow.Stdout);

        var splash = Run("ui-capture", home.BoardHome, env: new Dictionary<string, string>
        {
            ["BOARD_UI_SPLASH"] = "1",
            ["BOARD_UI_SPLASH_AT"] = "4400"
        });
        Assert.Equal(0, splash.ExitCode);
        Assert.Contains("KAIZEN.IO", splash.Stdout);
        Assert.Contains("PRESS ANY KEY", splash.Stdout);
        Assert.Contains("GROK DIESEL", splash.Stdout);
        Assert.Contains("FOUND 2 AGENTS", splash.Stdout);
    }

    [Fact]
    public void Two_sessions_keep_stable_slots_and_only_requester_needs_attention()
    {
        using var home = new TempHome();
        Emit(home, """{"sessionId":"a","eventId":"a1","kind":"check_in","data":{"name":"same","task":"one","project":"agent-build"}}""");
        Emit(home, """{"sessionId":"b","eventId":"b1","kind":"check_in","data":{"name":"same","task":"two","project":"agent-build"}}""");
        Emit(home, """{"sessionId":"a","eventId":"a2","kind":"request_attention","data":{"question":"Need a decision?","blocking":true,"requestId":"q1"}}""");

        var json = Run("list --json", home.BoardHome);
        Assert.Equal(0, json.ExitCode);
        using var doc = JsonDocument.Parse(json.Stdout);
        var sessions = doc.RootElement.GetProperty("sessions");
        Assert.Equal(2, sessions.GetArrayLength());
        Assert.Equal(1, sessions[0].GetProperty("slot").GetInt32());
        Assert.Equal(2, sessions[1].GetProperty("slot").GetInt32());
        Assert.Equal("blocked", sessions[0].GetProperty("state").GetString());
        Assert.Equal("working", sessions[1].GetProperty("state").GetString());
    }

    [Fact]
    public void Blocking_question_follow_up_then_same_request_returns()
    {
        using var home = new TempHome();
        Emit(home, """{"sessionId":"s","eventId":"1","kind":"check_in","data":{"task":"ask"}}""");
        Emit(home, """{"sessionId":"s","eventId":"2","kind":"request_attention","data":{"question":"Which key?","blocking":true,"requestId":"q1"}}""");
        Assert.Equal("blocked", State(home));

        Emit(home, """{"sessionId":"s","eventId":"3","kind":"turn.started","data":{"turnId":"t2"}}""");
        Assert.Equal("working", State(home));

        Emit(home, """{"sessionId":"s","eventId":"4","kind":"request_attention","data":{"question":"Which key?","blocking":true,"requestId":"q1"}}""");
        var json = Run("list --json", home.BoardHome);
        using var doc = JsonDocument.Parse(json.Stdout);
        var session = doc.RootElement.GetProperty("sessions")[0];
        Assert.Equal("blocked", session.GetProperty("state").GetString());
        Assert.Equal(1, session.GetProperty("requests").GetArrayLength());
        Assert.False(session.GetProperty("requests")[0].GetProperty("earlier").GetBoolean());
    }

    [Fact]
    public void Emit_retry_is_idempotent_and_invalid_kind_fails()
    {
        using var home = new TempHome();
        var first = Emit(home, """{"sessionId":"s","eventId":"same","kind":"check_in","data":{"task":"one"}}""");
        var second = Emit(home, """{"sessionId":"s","eventId":"same","kind":"check_in","data":{"task":"one"}}""");
        Assert.Equal(0, first.ExitCode);
        Assert.Equal(0, second.ExitCode);
        Assert.Equal("same", first.Stdout.Trim().Split('\n')[0]);

        var bad = Emit(home, """{"sessionId":"s","eventId":"x","kind":"nope","data":{}}""");
        Assert.NotEqual(0, bad.ExitCode);
        Assert.Contains("unsupported event type", bad.Stderr);
    }

    [Fact]
    public void Run_preserves_child_exit_status()
    {
        using var home = new TempHome();
        var command = OperatingSystem.IsWindows()
            ? "run -- cmd.exe /c exit 7"
            : "run -- /bin/sh -c \"exit 7\"";
        var result = Run(command, home.BoardHome);
        Assert.Equal(7, result.ExitCode);
    }

    [Fact]
    public void Hook_failure_does_not_fail_the_client()
    {
        using var home = new TempHome();
        var result = Run("hook grok", home.BoardHome, stdin: "{not json");
        Assert.Equal(0, result.ExitCode);
    }

    [Fact]
    public void Claude_hook_records_session_start()
    {
        using var home = new TempHome();
        var result = Run("hook claude", home.BoardHome, stdin: """{"session_id":"claude-1","hook_event_name":"SessionStart","cwd":"/tmp/demo"}""");
        Assert.Equal(0, result.ExitCode);
        var json = Run("list --json", home.BoardHome);
        using var doc = JsonDocument.Parse(json.Stdout);
        Assert.Equal("claude-1", doc.RootElement.GetProperty("sessions")[0].GetProperty("sessionId").GetString());
        Assert.Equal("idle", doc.RootElement.GetProperty("sessions")[0].GetProperty("state").GetString());
    }

    [Fact]
    public void Turn_end_and_idle_prompt_leave_the_session_ready()
    {
        using var home = new TempHome();
        Emit(home, """{"sessionId":"s","eventId":"1","kind":"session.started","data":{"client":"claude"}}""");
        Emit(home, """{"sessionId":"s","eventId":"2","kind":"turn.started","data":{"turnId":"t1"}}""");
        Assert.Equal("working", State(home));

        Emit(home, """{"sessionId":"s","eventId":"2b","kind":"tool.started","data":{"turnId":"t1","toolName":"Bash"}}""");
        Emit(home, """{"sessionId":"s","eventId":"3","kind":"turn.ended","data":{"turnId":"t1"}}""");
        Assert.Equal("review", State(home));
        var idle = Run("list --json", home.BoardHome);
        using (var idleDoc = JsonDocument.Parse(idle.Stdout))
        {
            var idleSession = idleDoc.RootElement.GetProperty("sessions")[0];
            if (idleSession.TryGetProperty("message", out var message))
                Assert.NotEqual("Running Bash", message.GetString());
        }

        Emit(home, """{"sessionId":"s","eventId":"4","kind":"notification","data":{"notificationType":"idle_prompt","message":"Waiting for your next prompt"}}""");
        Emit(home, """{"sessionId":"s","eventId":"5","kind":"notification","data":{"notificationType":"idle_prompt","message":"Waiting for your next prompt"}}""");
        var json = Run("list --json", home.BoardHome);
        using var doc = JsonDocument.Parse(json.Stdout);
        var session = doc.RootElement.GetProperty("sessions")[0];
        Assert.Equal("review", session.GetProperty("state").GetString());
        Assert.Equal(0, session.GetProperty("requests").GetArrayLength());
    }

    [Fact]
    public void Ready_session_becomes_idle_after_twenty_quiet_minutes()
    {
        using var ready = new TempHome();
        var stillReady = DateTimeOffset.UtcNow.AddMinutes(-19);
        Emit(ready, "{\"sessionId\":\"s\",\"eventId\":\"1\",\"at\":\"" + stillReady.AddSeconds(-30).ToString("o") + "\",\"kind\":\"turn.started\",\"data\":{\"turnId\":\"t1\"}}");
        Emit(ready, "{\"sessionId\":\"s\",\"eventId\":\"2\",\"at\":\"" + stillReady.ToString("o") + "\",\"kind\":\"turn.ended\",\"data\":{\"turnId\":\"t1\"}}");
        Assert.Equal("review", State(ready));

        using var idle = new TempHome();
        var expired = DateTimeOffset.UtcNow.AddMinutes(-21);
        Emit(idle, "{\"sessionId\":\"s\",\"eventId\":\"1\",\"at\":\"" + expired.AddSeconds(-30).ToString("o") + "\",\"kind\":\"turn.started\",\"data\":{\"turnId\":\"t1\"}}");
        Emit(idle, "{\"sessionId\":\"s\",\"eventId\":\"2\",\"at\":\"" + expired.ToString("o") + "\",\"kind\":\"turn.ended\",\"data\":{\"turnId\":\"t1\"}}");
        Assert.Equal("idle", State(idle));
    }

    [Fact]
    public void Ended_session_stays_hidden_after_its_ready_window_expires()
    {
        using var home = new TempHome();
        Emit(home, """{"sessionId":"gone","eventId":"g1","at":"2026-12-19T17:59:00Z","kind":"turn.started","data":{"turnId":"t1"}}""");
        Emit(home, """{"sessionId":"gone","eventId":"g2","at":"2026-12-19T18:00:00Z","kind":"turn.ended","data":{"turnId":"t1"}}""");
        Emit(home, """{"sessionId":"gone","eventId":"g3","at":"2026-12-19T18:01:00Z","kind":"session.ended","data":{}}""");

        var live = Run("list --json", home.BoardHome);
        using var liveDoc = JsonDocument.Parse(live.Stdout);
        Assert.Equal(0, liveDoc.RootElement.GetProperty("sessions").GetArrayLength());
    }

    static Dictionary<string, string> Panes(TempHome home, params string[] lines)
    {
        var file = Path.Combine(home.BoardHome, "panes.txt");
        Directory.CreateDirectory(home.BoardHome);
        File.WriteAllLines(file, lines);
        return new Dictionary<string, string> { ["BOARD_PANES_FILE"] = file };
    }

    static void SaveDestination(TempHome home, string session, string terminalId, int pid)
    {
        var locations = Path.Combine(home.BoardHome, "locations");
        Directory.CreateDirectory(locations);
        File.WriteAllText(Path.Combine(locations, "locations.json"),
            "{\"locations\":{\"" + session + "\":{\"host\":\"ghostty\",\"terminalId\":\"" + terminalId + "\",\"pid\":" + pid + "}}}");
    }

    [Fact]
    public void Grok_receipt_binds_an_mcp_report_that_is_too_old_to_pair_by_time()
    {
        using var home = new TempHome();
        Emit(home, """{"sessionId":"grok-1","eventId":"g1","kind":"session.started","data":{"client":"grok"}}""");
        Emit(home, """{"sessionId":"mcp-process","eventId":"mcp-old-1","at":"2026-01-01T00:00:00Z","via":"mcp","kind":"check_in","data":{"task":"old work","client":"mcp"}}""");

        var hook = Run("hook grok", home.BoardHome, stdin: """
            {"sessionId":"grok-1","hook_event_name":"PostToolUse","tool_name":"board__check_in","tool_response":"mcp-process mcp-old-1"}
            """);
        Assert.Equal(0, hook.ExitCode);

        var json = Run("list --json", home.BoardHome);
        using var doc = JsonDocument.Parse(json.Stdout);
        var sessions = doc.RootElement.GetProperty("sessions");
        Assert.Equal(1, sessions.GetArrayLength());
        Assert.Equal("grok-1", sessions[0].GetProperty("sessionId").GetString());
        Assert.Equal("old work", sessions[0].GetProperty("task").GetString());
    }

    [Fact]
    public void Setup_writes_the_stable_homebrew_link_instead_of_the_versioned_cellar_path()
    {
        using var home = new TempHome();
        var prefix = Path.Combine(home.Home, "homebrew");
        var cellar = Path.Combine(prefix, "Cellar", "board", "0.6.4", "bin");
        Directory.CreateDirectory(cellar);
        Directory.CreateDirectory(Path.Combine(prefix, "bin"));
        File.WriteAllText(Path.Combine(cellar, "board"), "");
        File.WriteAllText(Path.Combine(prefix, "bin", "board"), "");
        var env = new Dictionary<string, string> { ["BOARD_SETUP_EXE"] = Path.Combine(cellar, "board") };

        var preview = Run("setup codex", home.BoardHome, home: home.Home, env: env);
        Assert.Equal(0, preview.ExitCode);
        Assert.Contains(Path.Combine(prefix, "bin", "board") + " hook codex", preview.Stdout);
        Assert.DoesNotContain("Cellar", preview.Stdout);
    }

    [Fact]
    public void Subagent_card_shows_its_parent_and_J_or_L_does_nothing_on_it_or_an_empty_slot()
    {
        using var home = new TempHome();
        Emit(home, """{"sessionId":"parent-1","eventId":"1","kind":"check_in","data":{"task":"Research","name":"Mary Lamb","client":"codex"}}""");
        Emit(home, """{"sessionId":"child-1","eventId":"2","kind":"subagent.started","data":{"client":"codex","agentId":"child-1","agentType":"explorer","parentSessionId":"parent-1","cwd":"/x/agent-build"}}""");
        Emit(home, """{"sessionId":"child-1","eventId":"3","kind":"tool.started","data":{"client":"codex","toolName":"webrun","agentId":"child-1","parentSessionId":"parent-1"}}""");
        // The matching pane proves that J would open the picker if it ran.
        var env = Panes(home, "w1||t1||term-1||explorer agent-build||/tmp||100||/dev/ttys002");
        env["BOARD_UI_COLUMNS"] = "3";

        var list = Run("list --json", home.BoardHome);
        using var doc = JsonDocument.Parse(list.Stdout);
        var slots = doc.RootElement.GetProperty("sessions").EnumerateArray()
            .ToDictionary(s => s.GetProperty("sessionId").GetString()!, s => s.GetProperty("slot").GetInt32());
        Assert.Equal(1, slots["parent-1"]);
        Assert.Equal(0, slots["child-1"]);
        Assert.Contains("explorer", Run("list", home.BoardHome).Stdout);
        Assert.DoesNotContain("agent-build", Run("list", home.BoardHome).Stdout);

        env["BOARD_UI_COLUMNS"] = "3";
        env["BOARD_UI_KEYS"] = "down,down,down,down,2";
        var placed = Run("ui-capture", home.BoardHome, env: env);
        Assert.Equal(0, placed.ExitCode);

        env.Remove("BOARD_UI_KEYS");
        env["BOARD_UI_SELECT"] = "2";
        env["BOARD_UI_JUMP"] = "none";
        var card = Run("ui-capture", home.BoardHome, env: env);
        Assert.Equal(0, card.ExitCode);
        Assert.Contains("↳ explorer", card.Stdout);
        Assert.Contains("sub of Mary Lamb · slot 1", card.Stdout);
        Assert.DoesNotContain("Choose a Ghostty pane", card.Stdout);
        Assert.Contains("[J] jump", card.Stdout);

        env["BOARD_UI_SELECT"] = "3";
        var empty = Run("ui-capture", home.BoardHome, env: env);
        Assert.Equal(0, empty.ExitCode);
        Assert.DoesNotContain("Choose a Ghostty pane", empty.Stdout);
        Assert.Contains("[J] jump", empty.Stdout);
    }

    [Fact]
    public void Subagent_starts_in_the_list_and_a_slot_key_can_place_it()
    {
        using var home = new TempHome();
        Emit(home, """{"sessionId":"parent-1","eventId":"1","kind":"check_in","data":{"task":"Research","name":"Mary Lamb","client":"codex"}}""");
        Emit(home, """{"sessionId":"child-1","eventId":"2","kind":"subagent.started","data":{"client":"codex","agentId":"child-1","agentType":"explorer","parentSessionId":"parent-1"}}""");

        var started = Run("list --json", home.BoardHome);
        using var startedDoc = JsonDocument.Parse(started.Stdout);
        var startedSlots = startedDoc.RootElement.GetProperty("sessions").EnumerateArray()
            .ToDictionary(s => s.GetProperty("sessionId").GetString()!, s => s.GetProperty("slot").GetInt32());
        Assert.Equal(1, startedSlots["parent-1"]);
        Assert.Equal(0, startedSlots["child-1"]);

        var placed = Run("ui-capture", home.BoardHome, env: new Dictionary<string, string>
        {
            ["BOARD_UI_COLUMNS"] = "3",
            ["BOARD_UI_KEYS"] = "down,down,down,down,2"
        });
        Assert.Equal(0, placed.ExitCode);

        var after = Run("list --json", home.BoardHome);
        using var afterDoc = JsonDocument.Parse(after.Stdout);
        var afterSlots = afterDoc.RootElement.GetProperty("sessions").EnumerateArray()
            .ToDictionary(s => s.GetProperty("sessionId").GetString()!, s => s.GetProperty("slot").GetInt32());
        Assert.Equal(2, afterSlots["child-1"]);

        Emit(home, """{"sessionId":"child-1","eventId":"3","kind":"tool.started","data":{"client":"codex","toolName":"webrun","agentId":"child-1","parentSessionId":"parent-1"}}""");
        var later = Run("list --json", home.BoardHome);
        using var laterDoc = JsonDocument.Parse(later.Stdout);
        var laterSlots = laterDoc.RootElement.GetProperty("sessions").EnumerateArray()
            .ToDictionary(s => s.GetProperty("sessionId").GetString()!, s => s.GetProperty("slot").GetInt32());
        Assert.Equal(2, laterSlots["child-1"]);
    }

    [Fact]
    public void Without_ghostty_J_does_not_open_the_pane_picker()
    {
        if (OperatingSystem.IsMacOS())
            return;

        using var home = new TempHome();
        Emit(home, """{"sessionId":"a","eventId":"a1","kind":"check_in","data":{"task":"watch","name":"Grok Diesel","client":"grok"}}""");
        var env = new Dictionary<string, string> { ["BOARD_UI_JUMP"] = "none" };
        var capture = Run("ui-capture", home.BoardHome, env: env);
        Assert.Equal(0, capture.ExitCode);
        Assert.DoesNotContain("Choose a Ghostty pane", capture.Stdout);
        Assert.DoesNotContain("[J] jump", capture.Stdout);
        Assert.DoesNotContain("[L] link", capture.Stdout);
        Assert.Contains("Grok Diesel", capture.Stdout);

        var help = Run("ui-capture", home.BoardHome, env: new Dictionary<string, string> { ["BOARD_UI_HELP"] = "1" });
        Assert.Contains("Click selects a card.", help.Stdout);
        Assert.DoesNotContain("Ghostty", help.Stdout);
    }

    static void AssertJumpKeys(string stdout, bool offered)
    {
        if (offered)
        {
            Assert.Contains("[J] jump", stdout);
            Assert.Contains("[L] link", stdout);
            return;
        }

        Assert.DoesNotContain("[J] jump", stdout);
        Assert.DoesNotContain("[L] link", stdout);
    }

    static void Hook(TempHome home, string client, string json) =>
        Assert.Equal(0, Run("hook " + client, home.BoardHome, stdin: json).ExitCode);

    [Fact]
    public void Codex_async_question_tool_shows_question_until_the_answer_starts_a_turn()
    {
        using var home = new TempHome();
        Hook(home, "codex", """{"hook_event_name":"UserPromptSubmit","session_id":"cx","turn_id":"t1","cwd":"/tmp"}""");
        Hook(home, "codex", """{"hook_event_name":"PreToolUse","session_id":"cx","turn_id":"t1","tool_name":"request_user_input_async","tool_use_id":"call_q1","tool_input":{"questions":[{"id":"pick","header":"Pick","question":"Option A or option B?","options":[{"label":"A"},{"label":"B"}]}]}}""");
        Assert.Equal("question", State(home));
        Assert.Contains("Option A or option B?", Run("list", home.BoardHome).Stdout);

        // The async tool returns at once, and Codex waits with other tools.
        Hook(home, "codex", """{"hook_event_name":"PostToolUse","session_id":"cx","turn_id":"t1","tool_name":"request_user_input_async","tool_use_id":"call_q1"}""");
        Hook(home, "codex", """{"hook_event_name":"PreToolUse","session_id":"cx","turn_id":"t1","tool_name":"clocksleep","tool_use_id":"call_s1"}""");
        Assert.Equal("question", State(home));

        Hook(home, "codex", """{"hook_event_name":"UserPromptSubmit","session_id":"cx","turn_id":"t2","cwd":"/tmp"}""");
        Assert.Equal("working", State(home));
    }

    [Fact]
    public void Codex_auto_review_approval_stays_purple_with_a_robot_mark()
    {
        using var home = new TempHome();
        var transcript = Path.Combine(home.Home, "rollout.jsonl");
        var secret = "PRIVATE-PROMPT-TEXT";
        File.WriteAllLines(transcript,
        [
            """{"type":"session_meta","payload":{"id":"cx"}}""",
            """{"type":"turn_context","payload":{"turn_id":"t1","approvals_reviewer":"user","approval_policy":"on-request"}}""",
            "{\"type\":\"response_item\",\"payload\":{\"type\":\"message\",\"content\":\"" + secret + new string('x', 400_000) + "\"}}",
            """{"type":"turn_context","payload":{"turn_id":"t2","approvals_reviewer":"auto_review","approval_policy":"on-request"}}""",
            "{\"type\":\"response_item\",\"payload\":{\"type\":\"message\",\"content\":\"" + secret + "\"}}"
        ]);
        var path = transcript.Replace("\\", "\\\\");

        Hook(home, "codex", $$"""{"hook_event_name":"UserPromptSubmit","session_id":"cx","turn_id":"t2","cwd":"/tmp"}""");
        Hook(home, "codex", $$$"""{"hook_event_name":"PermissionRequest","session_id":"cx","turn_id":"t2","tool_name":"Bash","transcript_path":"{{{path}}}","tool_input":{"command":"make test"}}""");
        Assert.Equal("approval", State(home));
        var capture = Run("ui-capture", home.BoardHome);
        Assert.Contains("APPROVAL 🤖", capture.Stdout);
        Assert.Contains("🤖 auto-review", capture.Stdout);

        // A user-reviewed turn earlier in the same file gets no mark, even past a large message.
        Hook(home, "codex", $$$"""{"hook_event_name":"PermissionRequest","session_id":"cy","turn_id":"t1","tool_name":"Bash","transcript_path":"{{{path}}}","tool_input":{"command":"ls"}}""");
        var store = string.Join("\n", Directory.GetFiles(Path.Combine(home.BoardHome, "events")).Select(File.ReadAllText));
        Assert.Contains("\"autoReview\":true", store);
        Assert.Contains("\"autoReview\":false", store);
        Assert.DoesNotContain(secret, store);

        // Without a readable transcript the approval is purple with no mark.
        Hook(home, "codex", """{"hook_event_name":"PermissionRequest","session_id":"cz","turn_id":"t9","tool_name":"Bash","transcript_path":"/nope/rollout.jsonl"}""");
        Assert.Contains("\"sessionId\":\"cz\"", string.Join("\n", Directory.GetFiles(Path.Combine(home.BoardHome, "events")).Select(File.ReadAllText)));
    }

    [Fact]
    public void Permission_request_for_a_question_tool_shows_question_not_approval()
    {
        using var home = new TempHome();
        Hook(home, "codex", """{"hook_event_name":"UserPromptSubmit","session_id":"cx","turn_id":"t1","cwd":"/tmp"}""");
        Hook(home, "codex", """{"hook_event_name":"PermissionRequest","session_id":"cx","turn_id":"t1","tool_name":"request_user_input","tool_input":{"questions":[{"question":"Ship it?"}]}}""");
        Assert.Equal("question", State(home));
        Assert.Contains("Ship it?", Run("list", home.BoardHome).Stdout);
    }

    [Fact]
    public void Claude_ask_user_question_shows_question_until_the_tool_returns()
    {
        using var home = new TempHome();
        Hook(home, "claude", """{"hook_event_name":"UserPromptSubmit","session_id":"cl","prompt_id":"p1","cwd":"/tmp"}""");
        Hook(home, "claude", """{"hook_event_name":"PreToolUse","session_id":"cl","tool_name":"AskUserQuestion","tool_use_id":"toolu_q","tool_input":{"questions":[{"question":"Which file?","header":"File","options":[]}]}}""");
        Assert.Equal("question", State(home));
        Hook(home, "claude", """{"hook_event_name":"PostToolUse","session_id":"cl","tool_name":"AskUserQuestion","tool_use_id":"toolu_q"}""");
        Assert.Equal("working", State(home));
    }

    static void BoardTool(TempHome home, string session, string id, string at, string client = "grok", string? parent = null) =>
        Emit(home, "{\"sessionId\":\"" + session + "\",\"eventId\":\"" + id + "\",\"at\":\"" + at + "\",\"via\":\"hook:" + client + "\",\"kind\":\"tool.finished\",\"data\":{\"client\":\"" + client + "\",\"toolName\":\"board__complete\""
            + (parent is null ? "" : ",\"parentSessionId\":\"" + parent + "\"") + "}}");

    static void McpReport(TempHome home, string id, string at, string summary) =>
        Emit(home, "{\"sessionId\":\"mcp-1\",\"eventId\":\"" + id + "\",\"at\":\"" + at + "\",\"via\":\"mcp\",\"kind\":\"complete\",\"data\":{\"ok\":true,\"summary\":\"" + summary + "\",\"client\":\"mcp\"}}");

    [Fact]
    public void Mcp_reports_that_match_two_agents_by_time_go_to_the_agent_that_owns_the_mcp_session()
    {
        using var home = new TempHome();
        BoardTool(home, "grok-a", "h1", "2026-12-20T10:00:00Z");
        McpReport(home, "m1", "2026-12-20T10:00:00.050Z", "first");
        BoardTool(home, "grok-a", "h2", "2026-12-20T10:01:00Z");
        McpReport(home, "m2", "2026-12-20T10:01:00.050Z", "second");
        // Another agent runs a board tool at the same moment: by time alone, this report is ambiguous.
        BoardTool(home, "grok-a", "h3", "2026-12-20T10:02:00Z");
        BoardTool(home, "other", "o3", "2026-12-20T10:02:00.500Z");
        McpReport(home, "m3", "2026-12-20T10:02:00.050Z", "ambiguous");
        // No hook ran near this report.
        McpReport(home, "m4", "2026-12-20T10:05:00Z", "no hook nearby");

        var json = Run("list --json", home.BoardHome);
        using var doc = JsonDocument.Parse(json.Stdout);
        var ids = doc.RootElement.GetProperty("sessions").EnumerateArray().Select(s => s.GetProperty("sessionId").GetString()).ToList();
        Assert.DoesNotContain("mcp-1", ids);
        Assert.Equal(2, ids.Count);
        Assert.Contains("no hook nearby", Run("list", home.BoardHome).Stdout);
    }

    [Fact]
    public void Mcp_session_shared_by_an_agent_and_its_subagent_keeps_each_report_with_its_sender()
    {
        using var home = new TempHome();
        var t0 = DateTimeOffset.UtcNow;
        string At(double seconds) => t0.AddSeconds(seconds).ToString("o");
        BoardTool(home, "parent", "p1", At(0));
        McpReport(home, "m1", At(0.05), "parent report");
        BoardTool(home, "child", "c1", At(60), parent: "parent");
        McpReport(home, "m2", At(60.05), "child report");
        // The child and an unrelated agent both run a board tool: the child is in the owner's family.
        BoardTool(home, "child", "c2", At(120), parent: "parent");
        BoardTool(home, "other", "o2", At(120.5));
        McpReport(home, "m3", At(120.05), "child again");

        var json = Run("list --json", home.BoardHome);
        using var doc = JsonDocument.Parse(json.Stdout);
        var sessions = doc.RootElement.GetProperty("sessions").EnumerateArray()
            .ToDictionary(s => s.GetProperty("sessionId").GetString()!, s => s.TryGetProperty("message", out var m) ? m.GetString() ?? "" : "");
        Assert.DoesNotContain("mcp-1", sessions.Keys);
        Assert.Equal("parent report", sessions["parent"]);
        Assert.Equal("child again", sessions["child"]);
    }

    [Fact]
    public void Codex_never_owns_an_mcp_session_because_its_mcp_process_serves_several_threads()
    {
        using var home = new TempHome();
        BoardTool(home, "codex-a", "h1", "2026-12-20T10:00:00Z", client: "codex");
        McpReport(home, "m1", "2026-12-20T10:00:00.050Z", "clear match");
        McpReport(home, "m2", "2026-12-20T10:05:00Z", "no hook nearby");

        var json = Run("list --json", home.BoardHome);
        using var doc = JsonDocument.Parse(json.Stdout);
        var ids = doc.RootElement.GetProperty("sessions").EnumerateArray().Select(s => s.GetProperty("sessionId").GetString()).ToList();
        Assert.Contains("mcp-1", ids);
        Assert.Contains("codex-a", ids);
    }

    [Theory]
    [InlineData("?,esc")]
    [InlineData("enter,esc")]
    [InlineData("v,enter,esc,v")]
    [InlineData("l,esc")]
    public void Leaving_help_details_list_or_the_picker_shows_every_card_again(string keys)
    {
        using var home = new TempHome();
        for (var i = 1; i <= 9; i++)
            Emit(home, "{\"sessionId\":\"s" + i + "\",\"eventId\":\"e" + i + "\",\"kind\":\"check_in\",\"data\":{\"task\":\"Task " + i + "\",\"name\":\"Agent " + i + "\",\"client\":\"grok\"}}");
        var env = Panes(home);
        var plain = Run("ui-capture", home.BoardHome, env: env).Stdout.Count(c => c is '└' or '┗');
        Assert.True(plain >= 9);

        env["BOARD_UI_KEYS"] = keys;
        var back = Run("ui-capture", home.BoardHome, env: env);
        Assert.Equal(0, back.ExitCode);
        Assert.Equal(plain, back.Stdout.Count(c => c is '└' or '┗'));
    }

    [Fact]
    public void Jump_declines_a_closed_ghostty_pane_and_leaves_the_request_open()
    {
        using var home = new TempHome();
        Emit(home, """{"sessionId":"claude-1","eventId":"1","kind":"check_in","data":{"task":"wait","name":"John Ram","client":"claude"}}""");
        Emit(home, """{"sessionId":"claude-1","eventId":"2","kind":"request_attention","data":{"question":"Ship it?","blocking":true,"requestId":"r1"}}""");
        SaveDestination(home, "claude-1", "missing-terminal", 1);
        var env = Panes(home, "w1||t1||other-terminal||Grok Diesel - grok||/tmp||200||/dev/ttys001");

        var jump = Run("jump 1", home.BoardHome, env: env);
        Assert.NotEqual(0, jump.ExitCode);
        Assert.Contains("stale destination", jump.Stderr);
        Assert.Equal("blocked", State(home));
    }

    [Fact]
    public void Jump_declines_a_pane_whose_job_exited_and_leaves_the_request_open()
    {
        using var home = new TempHome();
        Emit(home, """{"sessionId":"claude-1","eventId":"1","kind":"check_in","data":{"task":"wait","name":"John Ram","client":"claude"}}""");
        Emit(home, """{"sessionId":"claude-1","eventId":"2","kind":"request_attention","data":{"question":"Ship it?","blocking":true,"requestId":"r1"}}""");
        SaveDestination(home, "claude-1", "term-1", 100);
        // The same pane still exists, but a different process now runs in it.
        var env = Panes(home, "w1||t1||term-1||John Ram||/tmp||999||/dev/ttys002");

        var jump = Run("jump 1", home.BoardHome, env: env);
        Assert.NotEqual(0, jump.ExitCode);
        Assert.Contains("stale destination", jump.Stderr);
        Assert.Equal("blocked", State(home));
    }

    [Fact]
    public void Jump_asks_to_choose_when_two_pane_titles_match_one_session()
    {
        using var home = new TempHome();
        Emit(home, """{"sessionId":"claude-1","eventId":"1","kind":"check_in","data":{"task":"wait","name":"John Ram","client":"claude"}}""");
        // Different titles and processes; both contain the conversation name.
        var byName = Panes(home,
            "w1||t1||term-1||◐ John Ram||/tmp||100||/dev/ttys002",
            "w1||t2||term-2||John Ram | agent-build||/tmp||200||/dev/ttys003",
            "w1||t3||term-3||Grok Diesel - grok||/tmp||300||/dev/ttys004");
        var jump = Run("jump 1", home.BoardHome, env: byName);
        Assert.NotEqual(0, jump.ExitCode);
        Assert.Contains("several Ghostty panes match", jump.Stderr);

        var byId = Panes(home,
            "w1||t1||term-1||resume claude-1||/tmp||100||/dev/ttys002",
            "w2||t1||term-9||tail claude-1.log||/tmp||900||/dev/ttys009");
        jump = Run("jump 1", home.BoardHome, env: byId);
        Assert.NotEqual(0, jump.ExitCode);
        Assert.Contains("several Ghostty panes match", jump.Stderr);
    }

    [Fact]
    public void Ambiguous_jump_in_the_dashboard_lists_both_panes_and_cancel_returns_to_the_board()
    {
        using var home = new TempHome();
        Emit(home, """{"sessionId":"claude-1","eventId":"1","kind":"check_in","data":{"task":"wait","name":"John Ram","client":"claude"}}""");
        // Ghostty lists a pane that does not match first; the picker puts the matches first.
        var env = Panes(home,
            "w1||t0||term-0||Grok Diesel - grok||/tmp||50||/dev/ttys001",
            "w1||t1||term-1||◐ John Ram||/tmp||100||/dev/ttys002",
            "w1||t2||term-2||John Ram | agent-build||/tmp||200||/dev/ttys003");

        env["BOARD_UI_JUMP"] = "1";
        var picker = Run("ui-capture", home.BoardHome, env: env);
        Assert.Equal(0, picker.ExitCode);
        Assert.Contains("Choose a Ghostty pane for slot 1", picker.Stdout);
        Assert.Contains("2 panes match this session. They are first.", picker.Stdout);
        var rows = picker.Stdout.Split('\n').Where(l => l.Contains("/dev/ttys")).ToList();
        Assert.Equal(3, rows.Count);
        Assert.Contains("▸ /dev/ttys002", rows[0]);
        Assert.Contains("/dev/ttys003", rows[1]);
        Assert.Contains("/dev/ttys001", rows[2]);

        env["BOARD_UI_JUMP"] = "cancel";
        var back = Run("ui-capture", home.BoardHome, env: env);
        Assert.Equal(0, back.ExitCode);
        Assert.Contains("[?] help", back.Stdout);
        Assert.DoesNotContain("Choose a Ghostty pane", back.Stdout);
        Assert.False(File.Exists(Path.Combine(home.BoardHome, "locations", "locations.json")));
    }

    [Fact]
    public void Finished_tool_clears_a_permission_that_had_no_tool_id()
    {
        using var home = new TempHome();
        Emit(home, """{"sessionId":"sub","eventId":"1","kind":"tool.started","data":{"client":"codex","toolName":"Bash","toolUseId":"exec-1","parentSessionId":"parent"}}""");
        Emit(home, """{"sessionId":"sub","eventId":"2","kind":"permission.pending","data":{"client":"codex","toolName":"Bash","toolUseId":""}}""");
        Assert.Equal("approval", State(home));
        Emit(home, """{"sessionId":"sub","eventId":"3","kind":"tool.finished","data":{"client":"codex","toolName":"Bash","toolUseId":"exec-1"}}""");
        Assert.Equal("working", State(home));
    }

    [Fact]
    public void Stopped_subagent_leaves_working_and_approval()
    {
        using var home = new TempHome();
        Emit(home, """{"sessionId":"parent","eventId":"p1","kind":"turn.started","data":{"client":"codex","turnId":"t1"}}""");
        Emit(home, """{"sessionId":"sub","eventId":"s1","kind":"subagent.started","data":{"client":"codex","parentSessionId":"parent","agentId":"sub"}}""");
        Emit(home, """{"sessionId":"sub","eventId":"s2","kind":"tool.started","data":{"client":"codex","toolName":"Bash","toolUseId":"exec-1"}}""");
        Emit(home, """{"sessionId":"sub","eventId":"s3","kind":"permission.pending","data":{"client":"codex","toolName":"Bash"}}""");
        Assert.Equal("approval", StateOf(home, "sub"));
        Emit(home, """{"sessionId":"sub","eventId":"s4","kind":"subagent.stopped","data":{"client":"codex","parentSessionId":"parent","agentId":"sub"}}""");
        Assert.Throws<InvalidOperationException>(() => StateOf(home, "sub"));
        Assert.Equal("working", StateOf(home, "parent"));
    }

    [Fact]
    public void A_stopped_subagent_takes_no_card_and_frees_no_parent_slot()
    {
        using var home = new TempHome();
        Emit(home, """{"sessionId":"parent","eventId":"p1","kind":"turn.started","data":{"client":"claude","turnId":"t1"}}""");
        Emit(home, """{"sessionId":"a26721c7ef0033668","eventId":"s1","kind":"subagent.stopped","data":{"client":"claude","parentSessionId":"parent","agentId":"a26721c7ef0033668"}}""");
        var json = Run("list --json", home.BoardHome);
        using var doc = JsonDocument.Parse(json.Stdout);
        var ids = doc.RootElement.GetProperty("sessions").EnumerateArray().Select(s => s.GetProperty("sessionId").GetString()).ToList();
        Assert.Equal(["parent"], ids);
        Assert.Equal("working", StateOf(home, "parent"));
    }

    [Fact]
    public void A_placed_slot_survives_while_the_store_has_no_events_for_it()
    {
        using var home = new TempHome();
        Emit(home, """{"sessionId":"grok","eventId":"g1","kind":"check_in","data":{"task":"t","name":"Grok Diesel","client":"grok"}}""");
        Emit(home, """{"sessionId":"codex","eventId":"c1","kind":"check_in","data":{"task":"t","client":"codex"}}""");
        Run("defrag", home.BoardHome);
        var slots = File.ReadAllText(Path.Combine(home.BoardHome, "slots", "slots.json"));
        File.WriteAllText(Path.Combine(home.BoardHome, "slots", "slots.json"), slots.Replace("\"grok\": 1", "\"grok\": 5").Replace("\"codex\": 2", "\"codex\": 2"));

        // Wipe the events, as after a store reset, and let a replay run with no Grok events.
        foreach (var file in Directory.GetFiles(Path.Combine(home.BoardHome, "events")))
            File.Delete(file);
        Emit(home, """{"sessionId":"new","eventId":"n1","kind":"check_in","data":{"task":"t","client":"claude"}}""");
        Run("list --json", home.BoardHome);

        Emit(home, """{"sessionId":"grok","eventId":"g2","kind":"turn.started","data":{"client":"grok","turnId":"t2"}}""");
        var json = Run("list --json", home.BoardHome);
        using var doc = JsonDocument.Parse(json.Stdout);
        var bySession = doc.RootElement.GetProperty("sessions").EnumerateArray()
            .ToDictionary(s => s.GetProperty("sessionId").GetString()!, s => s.GetProperty("slot").GetInt32());
        Assert.Equal(5, bySession["grok"]);
        Assert.Equal(1, bySession["new"]);
    }

    [Fact]
    public void Agent_needs_input_puts_a_working_session_in_approval()
    {
        using var home = new TempHome();
        Emit(home, """{"sessionId":"claude-1","eventId":"1","kind":"turn.started","data":{"client":"claude","turnId":"t1"}}""");
        Emit(home, """{"sessionId":"claude-1","eventId":"2","kind":"tool.started","data":{"client":"claude","toolName":"Skill"}}""");
        Assert.Equal("working", State(home));
        Emit(home, """{"sessionId":"claude-1","eventId":"3","kind":"notification","data":{"client":"claude","notificationType":"agent_needs_input","message":"Claude wants to use your computer"}}""");
        Assert.Equal("approval", State(home));
    }

    [Fact]
    public void Late_turn_end_does_not_stop_the_current_turn()
    {
        using var home = new TempHome();
        Emit(home, """{"sessionId":"s","eventId":"1","kind":"turn.started","data":{"turnId":"t2"}}""");
        Emit(home, """{"sessionId":"s","eventId":"2","kind":"turn.ended","data":{"turnId":"t1"}}""");
        Assert.Equal("working", State(home));
    }

    [Fact]
    public void New_prompt_clears_a_previous_failure()
    {
        using var home = new TempHome();
        Emit(home, """{"sessionId":"s","eventId":"1","kind":"task.failed","data":{"summary":"stopped"}}""");
        Assert.Equal("failed", State(home));
        Emit(home, """{"sessionId":"s","eventId":"2","kind":"turn.started","data":{"turnId":"t2"}}""");
        Assert.Equal("working", State(home));
    }

    [Fact]
    public void Codex_rename_shows_the_newest_name_from_the_session_index()
    {
        using var home = new TempHome();
        var codex = Path.Combine(home.Home, ".codex");
        Directory.CreateDirectory(codex);
        File.WriteAllLines(Path.Combine(codex, "session_index.jsonl"),
        [
            """{"id":"thread-1","thread_name":"Mary had a Lamb","updated_at":"2026-12-20T03:49:37Z"}""",
            """{"id":"thread-2","thread_name":"Other","updated_at":"2026-12-20T04:00:00Z"}""",
            """{"id":"thread-1","thread_name":"Mary Lamb","updated_at":"2026-12-20T21:51:32Z"}""",
            """{"id":"thread-1","thread_name":"Stale copy","updated_at":"2026-12-19T00:00:00Z"}"""
        ]);
        Emit(home, """{"sessionId":"thread-1","eventId":"1","kind":"turn.started","data":{"client":"codex","turnId":"t1"}}""");

        var list = Run("list", home.BoardHome, home: home.Home);
        Assert.Equal(0, list.ExitCode);
        Assert.Contains("Mary Lamb", list.Stdout);
        Assert.DoesNotContain("Mary had a Lamb", list.Stdout);
    }

    [Fact]
    public void Link_picker_opens_takes_keys_and_cancels_back_to_the_board()
    {
        using var home = new TempHome();
        Emit(home, """{"sessionId":"s1","eventId":"1","kind":"check_in","data":{"task":"t","name":"Grok Diesel","client":"grok"}}""");
        var env = Panes(home, "w1||t1||term-1||Grok Diesel - grok||/tmp||100||/dev/ttys001");
        env["BOARD_UI_LINK"] = "1";
        var picker = Run("ui-capture", home.BoardHome, env: env);
        Assert.Equal(0, picker.ExitCode);
        Assert.Contains("Link slot 1 to a Ghostty pane", picker.Stdout);

        env["BOARD_UI_LINK"] = "keys";
        var back = Run("ui-capture", home.BoardHome, env: env);
        Assert.Equal(0, back.ExitCode);
        Assert.Contains("[?] help", back.Stdout);
        Assert.DoesNotContain("Enter confirm", back.Stdout);
    }

    [Fact]
    public void Missing_claude_session_is_ended_after_the_grace_period()
    {
        using var home = new TempHome();
        var sessions = Path.Combine(home.Home, ".claude", "sessions");
        Directory.CreateDirectory(sessions);
        File.WriteAllText(Path.Combine(sessions, "1.json"),
            "{\"pid\":" + Environment.ProcessId + ",\"sessionId\":\"live-claude\"}");

        Emit(home, """{"sessionId":"live-claude","eventId":"1","at":"2026-12-19T18:00:00Z","kind":"session.started","data":{"client":"claude"}}""");
        Emit(home, """{"sessionId":"dead-claude","eventId":"2","at":"2026-12-19T18:00:00Z","kind":"session.started","data":{"client":"claude"}}""");

        var json = Run("list --json", home.BoardHome, home: home.Home);
        using var doc = JsonDocument.Parse(json.Stdout);
        var states = doc.RootElement.GetProperty("sessions").EnumerateArray()
            .ToDictionary(s => s.GetProperty("sessionId").GetString()!, s => s.GetProperty("state").GetString());
        Assert.Equal("idle", states["live-claude"]);
        Assert.False(states.ContainsKey("dead-claude"));

        var all = Run("list --json --all", home.BoardHome, home: home.Home);
        using var allDoc = JsonDocument.Parse(all.Stdout);
        var allStates = allDoc.RootElement.GetProperty("sessions").EnumerateArray()
            .ToDictionary(s => s.GetProperty("sessionId").GetString()!, s => s.GetProperty("state").GetString());
        Assert.Equal("ended", allStates["dead-claude"]);
    }

    [Fact]
    public void Ended_sessions_leave_the_live_list_and_return_in_the_same_slot()
    {
        using var home = new TempHome();
        Emit(home, """{"sessionId":"keep","eventId":"k1","kind":"check_in","data":{"task":"stay"}}""");
        Emit(home, """{"sessionId":"gone","eventId":"g1","kind":"check_in","data":{"task":"leave"}}""");
        Emit(home, """{"sessionId":"gone","eventId":"g2","kind":"session.ended","data":{}}""");

        var live = Run("list --json", home.BoardHome);
        using var liveDoc = JsonDocument.Parse(live.Stdout);
        var liveSessions = liveDoc.RootElement.GetProperty("sessions");
        Assert.Equal(1, liveSessions.GetArrayLength());
        Assert.Equal("keep", liveSessions[0].GetProperty("sessionId").GetString());

        var all = Run("list --json --all", home.BoardHome);
        using var allDoc = JsonDocument.Parse(all.Stdout);
        Assert.Equal(2, allDoc.RootElement.GetProperty("sessions").GetArrayLength());

        Emit(home, """{"sessionId":"gone","eventId":"g3","kind":"session.started","data":{"client":"claude"}}""");
        var back = Run("list --json", home.BoardHome);
        using var backDoc = JsonDocument.Parse(back.Stdout);
        var returned = backDoc.RootElement.GetProperty("sessions").EnumerateArray()
            .Single(s => s.GetProperty("sessionId").GetString() == "gone");
        Assert.Equal(2, returned.GetProperty("slot").GetInt32());
        Assert.Equal("idle", returned.GetProperty("state").GetString());
    }

    [Fact]
    public void Memory_agent_stays_in_the_list_and_takes_no_slot()
    {
        using var home = new TempHome();
        Emit(home, """{"sessionId":"agent","eventId":"a1","kind":"check_in","data":{"task":"watch","client":"codex"}}""");
        Emit(home, """{"sessionId":"mem","eventId":"m1","kind":"check_in","data":{"task":"memories_v2","client":"codex"}}""");

        var live = Run("list --json", home.BoardHome);
        using var doc = JsonDocument.Parse(live.Stdout);
        var slots = doc.RootElement.GetProperty("sessions").EnumerateArray()
            .ToDictionary(s => s.GetProperty("sessionId").GetString()!, s => s.GetProperty("slot").GetInt32());
        Assert.Equal(1, slots["agent"]);
        Assert.Equal(0, slots["mem"]);
    }

    [Fact]
    public void Codex_memory_thread_in_the_memories_v2_folder_stays_in_the_list()
    {
        using var home = new TempHome();
        Hook(home, "codex", """{"hook_event_name":"SessionStart","session_id":"work","cwd":"/tmp/project"}""");
        Hook(home, "codex", """{"hook_event_name":"SessionStart","session_id":"mem","cwd":"/Users/me/.codex/memories_v2"}""");

        var live = Run("list --json", home.BoardHome);
        using var doc = JsonDocument.Parse(live.Stdout);
        var sessions = doc.RootElement.GetProperty("sessions").EnumerateArray()
            .ToDictionary(s => s.GetProperty("sessionId").GetString()!, s => s);
        Assert.Equal(1, sessions["work"].GetProperty("slot").GetInt32());
        Assert.Equal(0, sessions["mem"].GetProperty("slot").GetInt32());
        Assert.Contains("memories_v2", Run("list", home.BoardHome).Stdout);
    }

    [Fact]
    public void Non_codex_session_with_a_memory_label_still_takes_a_slot()
    {
        using var home = new TempHome();
        Emit(home, """{"sessionId":"grok","eventId":"g1","kind":"check_in","data":{"task":"memories_v2","client":"grok"}}""");
        Emit(home, """{"sessionId":"claude","eventId":"c1","kind":"check_in","data":{"task":"watch memories_v2","client":"claude"}}""");

        var live = Run("list --json", home.BoardHome);
        using var doc = JsonDocument.Parse(live.Stdout);
        var slots = doc.RootElement.GetProperty("sessions").EnumerateArray()
            .ToDictionary(s => s.GetProperty("sessionId").GetString()!, s => s.GetProperty("slot").GetInt32());
        Assert.Equal(1, slots["grok"]);
        Assert.Equal(2, slots["claude"]);
    }

    [Fact]
    public void Unslot_frees_the_slot_until_the_session_reports_again()
    {
        using var home = new TempHome();
        Emit(home, """{"sessionId":"keep","eventId":"k1","kind":"check_in","data":{"task":"stay"}}""");
        var capture = Run("ui-capture", home.BoardHome, env: new Dictionary<string, string>
        {
            ["BOARD_UI_SELECT"] = "1",
            ["BOARD_UI_KEYS"] = "x"
        });
        Assert.Equal(0, capture.ExitCode);

        var unslotted = Run("list --json", home.BoardHome);
        using var unslottedDoc = JsonDocument.Parse(unslotted.Stdout);
        Assert.Equal(0, unslottedDoc.RootElement.GetProperty("sessions")[0].GetProperty("slot").GetInt32());

        Emit(home, """{"sessionId":"keep","eventId":"k2","kind":"update_status","data":{"message":"back"}}""");
        var back = Run("list --json", home.BoardHome);
        using var backDoc = JsonDocument.Parse(back.Stdout);
        Assert.Equal(1, backDoc.RootElement.GetProperty("sessions")[0].GetProperty("slot").GetInt32());
    }

    [Fact]
    public void Finished_tool_clears_the_running_message()
    {
        using var home = new TempHome();
        Emit(home, """{"sessionId":"tool","eventId":"t1","kind":"check_in","data":{"task":"build"}}""");
        Emit(home, """{"sessionId":"tool","eventId":"t2","kind":"tool.started","data":{"toolName":"Bash","toolUseId":"bash-1"}}""");
        Emit(home, """{"sessionId":"tool","eventId":"t3","kind":"tool.finished","data":{"toolName":"Bash","toolUseId":"bash-1"}}""");

        var list = Run("list", home.BoardHome);
        Assert.Contains("working", list.Stdout);
        Assert.DoesNotContain("Running Bash", list.Stdout);
    }

    [Fact]
    public void Quiet_working_session_becomes_stale_and_a_question_stays_visible()
    {
        using var home = new TempHome();
        var quiet = DateTimeOffset.UtcNow.AddMinutes(-31).ToString("o");
        Emit(home, "{\"sessionId\":\"quiet\",\"eventId\":\"q1\",\"kind\":\"check_in\",\"at\":\"" + quiet + "\",\"data\":{\"task\":\"wait\"}}");
        Assert.Equal("stale", StateOf(home, "quiet"));

        Emit(home, """{"sessionId":"quiet","eventId":"q2","kind":"update_status","data":{"message":"again"}}""");
        Assert.Equal("working", StateOf(home, "quiet"));

        Emit(home, "{\"sessionId\":\"ask\",\"eventId\":\"a1\",\"kind\":\"check_in\",\"at\":\"" + quiet + "\",\"data\":{\"task\":\"ask\"}}");
        Emit(home, "{\"sessionId\":\"ask\",\"eventId\":\"a2\",\"kind\":\"request_attention\",\"at\":\"" + quiet + "\",\"data\":{\"requestId\":\"r1\",\"question\":\"Which branch?\",\"blocking\":true}}");
        Assert.Equal("blocked", StateOf(home, "ask"));
    }

    [Fact]
    public void Quiet_memory_agent_leaves_the_list_after_an_hour()
    {
        using var home = new TempHome();
        var quiet = DateTimeOffset.UtcNow.AddMinutes(-61).ToString("o");
        Emit(home, "{\"sessionId\":\"mem\",\"eventId\":\"m1\",\"kind\":\"check_in\",\"at\":\"" + quiet + "\",\"data\":{\"task\":\"memories_v2\",\"client\":\"codex\"}}");

        var live = Run("list --json", home.BoardHome);
        using var liveDoc = JsonDocument.Parse(live.Stdout);
        Assert.Equal(0, liveDoc.RootElement.GetProperty("sessions").GetArrayLength());

        Emit(home, """{"sessionId":"mem","eventId":"m2","kind":"tool.started","data":{"toolName":"Bash","client":"codex"}}""");
        var back = Run("list --json", home.BoardHome);
        using var backDoc = JsonDocument.Parse(back.Stdout);
        Assert.Equal(0, backDoc.RootElement.GetProperty("sessions")[0].GetProperty("slot").GetInt32());
    }

    [Fact]
    public void Quiet_list_session_leaves_and_a_quiet_slotted_session_stays()
    {
        using var home = new TempHome();
        var quiet = DateTimeOffset.UtcNow.AddMinutes(-61).ToString("o");
        Emit(home, "{\"sessionId\":\"slotted\",\"eventId\":\"s1\",\"kind\":\"check_in\",\"at\":\"" + quiet + "\",\"data\":{\"task\":\"stay on the card\"}}");
        Emit(home, "{\"sessionId\":\"listed\",\"eventId\":\"l1\",\"kind\":\"check_in\",\"at\":\"" + quiet + "\",\"data\":{\"task\":\"wait in the list\"}}");
        var capture = Run("ui-capture", home.BoardHome, env: new Dictionary<string, string>
        {
            ["BOARD_UI_SELECT"] = "2",
            ["BOARD_UI_KEYS"] = "x"
        });
        Assert.Equal(0, capture.ExitCode);

        var live = Run("list --json", home.BoardHome);
        using var liveDoc = JsonDocument.Parse(live.Stdout);
        var ids = liveDoc.RootElement.GetProperty("sessions").EnumerateArray()
            .Select(s => s.GetProperty("sessionId").GetString())
            .ToList();
        Assert.Equal(["slotted"], ids);
        Assert.Equal(1, liveDoc.RootElement.GetProperty("sessions")[0].GetProperty("slot").GetInt32());
        Assert.Equal("stale", liveDoc.RootElement.GetProperty("sessions")[0].GetProperty("state").GetString());

        Emit(home, """{"sessionId":"listed","eventId":"l2","kind":"update_status","data":{"message":"back"}}""");
        var back = Run("list --json", home.BoardHome);
        using var backDoc = JsonDocument.Parse(back.Stdout);
        var returned = backDoc.RootElement.GetProperty("sessions").EnumerateArray()
            .Single(s => s.GetProperty("sessionId").GetString() == "listed");
        Assert.Equal(2, returned.GetProperty("slot").GetInt32());
    }

    [Fact]
    public void Ended_slot_is_reused_by_the_next_session()
    {
        using var home = new TempHome();
        Emit(home, """{"sessionId":"keep","eventId":"k1","kind":"check_in","data":{"task":"stay"}}""");
        Emit(home, """{"sessionId":"gone","eventId":"g1","kind":"check_in","data":{"task":"leave"}}""");
        Emit(home, """{"sessionId":"gone","eventId":"g2","kind":"session.ended","data":{}}""");
        Emit(home, """{"sessionId":"next","eventId":"n1","kind":"check_in","data":{"task":"arrive"}}""");

        var live = Run("list --json", home.BoardHome);
        using var liveDoc = JsonDocument.Parse(live.Stdout);
        var slots = liveDoc.RootElement.GetProperty("sessions").EnumerateArray()
            .ToDictionary(s => s.GetProperty("sessionId").GetString()!, s => s.GetProperty("slot").GetInt32());
        Assert.Equal(1, slots["keep"]);
        Assert.Equal(2, slots["next"]);
        Assert.False(slots.ContainsKey("gone"));
    }

    [Fact]
    public void Thirteenth_live_session_waits_in_overflow_until_defrag_has_room()
    {
        using var home = new TempHome();
        for (var i = 1; i <= 13; i++)
            Emit(home, "{\"sessionId\":\"s" + i + "\",\"eventId\":\"e" + i + "\",\"kind\":\"check_in\",\"data\":{\"task\":\"agent " + i + "\"}}");

        var live = Run("list --json", home.BoardHome);
        using var liveDoc = JsonDocument.Parse(live.Stdout);
        var sessions = liveDoc.RootElement.GetProperty("sessions").EnumerateArray().ToList();
        Assert.Equal(13, sessions.Count);
        Assert.Equal(12, sessions.Count(s => s.GetProperty("slot").GetInt32() is >= 1 and <= 12));
        Assert.Equal(1, sessions.Count(s => s.GetProperty("slot").GetInt32() == 0));

        Emit(home, """{"sessionId":"s1","eventId":"end1","kind":"session.ended","data":{}}""");
        var defrag = Run("defrag", home.BoardHome);
        Assert.Equal(0, defrag.ExitCode);
        var packed = Run("list --json", home.BoardHome);
        using var packedDoc = JsonDocument.Parse(packed.Stdout);
        var packedSlots = packedDoc.RootElement.GetProperty("sessions").EnumerateArray()
            .Select(s => s.GetProperty("slot").GetInt32())
            .OrderBy(slot => slot)
            .ToArray();
        Assert.Equal(Enumerable.Range(1, 12).ToArray(), packedSlots);
    }

    [Fact]
    public void Overflow_list_fills_down_then_opens_a_column_to_the_right()
    {
        using var home = new TempHome();
        for (var i = 1; i <= 12; i++)
            Emit(home, "{\"sessionId\":\"s" + i + "\",\"eventId\":\"e" + i + "\",\"kind\":\"check_in\",\"data\":{\"task\":\"agent " + i + "\",\"name\":\"Agent " + i + "\",\"client\":\"grok\"}}");
        for (var i = 1; i <= 20; i++)
            Emit(home, "{\"sessionId\":\"sub" + i + "\",\"eventId\":\"c" + i + "\",\"kind\":\"subagent.started\",\"data\":{\"client\":\"codex\",\"agentId\":\"sub" + i + "\",\"agentType\":\"worker" + i + "\",\"parentSessionId\":\"s1\"}}");

        var frame = Run("ui-capture", home.BoardHome, env: Ui(0, 110, 36));
        Assert.Equal(0, frame.ExitCode);
        Assert.Contains("OVERFLOW", frame.Stdout);
        var lines = frame.Stdout.Replace("\r", "").Split('\n');
        Assert.Contains(lines, line =>
        {
            var first = line.IndexOf("worker", StringComparison.Ordinal);
            return first >= 0 && line.IndexOf("worker", first + "worker".Length, StringComparison.Ordinal) >= 0;
        });
        var overflowAt = Array.FindIndex(lines, line => line.Contains("OVERFLOW", StringComparison.Ordinal));
        var footerAt = Array.FindIndex(lines, line => line.Contains("[?] help", StringComparison.Ordinal));
        Assert.True(overflowAt >= 0 && footerAt > overflowAt);
        Assert.Contains(lines.Skip(overflowAt).Take(footerAt - overflowAt), line => line.Contains("worker1", StringComparison.Ordinal));
    }

    [Fact]
    public void Grok_hook_receipt_binds_mcp_report_to_the_calling_session()
    {
        using var home = new TempHome();
        Emit(home, """{"sessionId":"grok-1","eventId":"g1","kind":"session.started","data":{"client":"grok"}}""");
        var mcp = Emit(home, """{"sessionId":"mcp-process","eventId":"mcp1","via":"mcp","kind":"check_in","data":{"task":"same work","client":"mcp"}}""");
        Assert.Equal(0, mcp.ExitCode);

        var hook = Run("hook grok", home.BoardHome, stdin: """
            {"sessionId":"grok-1","hook_event_name":"PostToolUse","tool_name":"board__check_in","tool_response":"mcp-process mcp1"}
            """);
        Assert.Equal(0, hook.ExitCode);

        var json = Run("list --json", home.BoardHome);
        using var doc = JsonDocument.Parse(json.Stdout);
        var sessions = doc.RootElement.GetProperty("sessions");
        Assert.Equal(1, sessions.GetArrayLength());
        Assert.Equal("grok-1", sessions[0].GetProperty("sessionId").GetString());
        Assert.Equal("same work", sessions[0].GetProperty("task").GetString());
        Assert.Equal("grok", sessions[0].GetProperty("client").GetString());
    }

    [Fact]
    public void Nearby_board_tool_hook_pairs_an_unmatched_mcp_report()
    {
        using var home = new TempHome();
        Emit(home, """{"sessionId":"grok-1","eventId":"g1","at":"2026-12-19T18:00:00Z","kind":"tool.started","data":{"client":"grok","toolName":"board__check_in"}}""");
        Emit(home, """{"sessionId":"mcp-process","eventId":"mcp1","at":"2026-12-19T18:00:00.200Z","via":"mcp","kind":"check_in","data":{"task":"same work","client":"mcp"}}""");

        var json = Run("list --json", home.BoardHome);
        using var doc = JsonDocument.Parse(json.Stdout);
        var sessions = doc.RootElement.GetProperty("sessions");
        Assert.Equal(1, sessions.GetArrayLength());
        Assert.Equal("grok-1", sessions[0].GetProperty("sessionId").GetString());
        Assert.Equal("same work", sessions[0].GetProperty("task").GetString());
    }

    [Fact]
    public void Mcp_check_out_does_not_hide_a_live_hook_session()
    {
        using var home = new TempHome();
        Emit(home, """{"sessionId":"grok-1","eventId":"g1","via":"hook:grok","kind":"session.started","data":{"client":"grok"}}""");
        Emit(home, """{"sessionId":"grok-1","eventId":"g2","via":"hook:grok","kind":"turn.started","data":{"client":"grok","turnId":"t1"}}""");
        Emit(home, """{"sessionId":"grok-1","eventId":"m1","via":"mcp","kind":"check_out","data":{}}""");
        Emit(home, """{"sessionId":"grok-1","eventId":"g3","via":"hook:grok","kind":"turn.ended","data":{"client":"grok","turnId":"t1"}}""");

        var json = Run("list --json", home.BoardHome);
        using var doc = JsonDocument.Parse(json.Stdout);
        var sessions = doc.RootElement.GetProperty("sessions");
        Assert.Equal(1, sessions.GetArrayLength());
        Assert.Equal("grok-1", sessions[0].GetProperty("sessionId").GetString());
        Assert.Equal("review", sessions[0].GetProperty("state").GetString());
    }

    [Fact]
    public void Later_tool_activity_reopens_a_session_after_mcp_complete()
    {
        using var home = new TempHome();
        Emit(home, """{"sessionId":"grok-1","eventId":"g1","kind":"session.started","data":{"client":"grok"}}""");
        Emit(home, """{"sessionId":"grok-1","eventId":"m1","via":"mcp","kind":"complete","data":{"ok":true,"summary":"done"}}""");
        Assert.Equal("review", State(home));
        Emit(home, """{"sessionId":"grok-1","eventId":"g2","kind":"tool.started","data":{"client":"grok","toolName":"read_file"}}""");
        Assert.Equal("working", State(home));
    }

    [Fact]
    public void Setup_preview_writes_nothing_and_apply_is_idempotent()
    {
        using var home = new TempHome();
        var settings = Path.Combine(home.Home, ".claude", "settings.json");
        Directory.CreateDirectory(Path.GetDirectoryName(settings)!);
        File.WriteAllText(settings, """
            {
              "hooks": {
                "SessionStart": [
                  { "hooks": [ { "type": "command", "command": "echo keep-me" } ] }
                ]
              },
              "mcpServers": {
                "other": { "command": "other-server" }
              }
            }
            """);

        var preview = Run("setup claude", home.BoardHome, home: home.Home);
        Assert.Equal(0, preview.ExitCode);
        Assert.Contains("Preview only", preview.Stdout);
        Assert.Contains("keep-me", File.ReadAllText(settings));
        Assert.DoesNotContain("hook claude", File.ReadAllText(settings));

        var apply1 = Run("setup claude --apply", home.BoardHome, home: home.Home);
        Assert.Equal(0, apply1.ExitCode);
        var afterFirst = File.ReadAllText(settings);
        var firstCount = Count(afterFirst, "hook claude");
        Assert.True(firstCount >= 1);

        var apply2 = Run("setup claude --apply", home.BoardHome, home: home.Home);
        Assert.Equal(0, apply2.ExitCode);
        var text = File.ReadAllText(settings);
        Assert.Contains("keep-me", text);
        Assert.Contains("other-server", text);
        Assert.Equal(firstCount, Count(text, "hook claude"));
    }

    [Fact]
    public void Claude_setup_registers_the_mcp_server_where_claude_code_reads_it()
    {
        using var home = new TempHome();
        var settings = Path.Combine(home.Home, ".claude", "settings.json");
        var user = Path.Combine(home.Home, ".claude.json");
        Directory.CreateDirectory(Path.GetDirectoryName(settings)!);
        // An earlier Board wrote its server into settings.json, where Claude Code ignores it.
        File.WriteAllText(settings, """{"mcpServers":{"board":{"command":"old-board","args":["mcp"]}}}""");
        File.WriteAllText(user, """
            {
              "numStartups": 20,
              "tipsHistory": { "note": "<keep> & café" },
              "mcpServers": { "other": { "type": "stdio", "command": "other-server", "args": [] } },
              "projects": { "/tmp/x": { "allowedTools": [] } }
            }
            """);

        var preview = Run("setup claude", home.BoardHome, home: home.Home);
        Assert.Equal(0, preview.ExitCode);
        Assert.Contains(user, preview.Stdout);
        Assert.DoesNotContain("\"board\"", File.ReadAllText(user));

        for (var i = 0; i < 2; i++)
            Assert.Equal(0, Run("setup claude --apply", home.BoardHome, home: home.Home).ExitCode);

        using var doc = JsonDocument.Parse(File.ReadAllText(user));
        var servers = doc.RootElement.GetProperty("mcpServers");
        Assert.Equal("stdio", servers.GetProperty("board").GetProperty("type").GetString());
        Assert.Equal("mcp", servers.GetProperty("board").GetProperty("args")[0].GetString());
        Assert.Equal("other-server", servers.GetProperty("other").GetProperty("command").GetString());
        Assert.Equal(20, doc.RootElement.GetProperty("numStartups").GetInt32());
        Assert.True(doc.RootElement.GetProperty("projects").TryGetProperty("/tmp/x", out _));
        // Text stays as written: no \u003C or \u00E9 escapes.
        Assert.Contains("<keep> & café", File.ReadAllText(user));

        var settingsText = File.ReadAllText(settings);
        Assert.DoesNotContain("old-board", settingsText);
        Assert.DoesNotContain("mcpServers", settingsText);
        Assert.Contains("hook claude", settingsText);
    }

    [Fact]
    public void Setup_again_repairs_old_and_duplicate_board_hooks()
    {
        using var home = new TempHome();
        var hooksPath = Path.Combine(home.Home, ".codex", "hooks.json");
        Directory.CreateDirectory(Path.GetDirectoryName(hooksPath)!);
        File.WriteAllText(hooksPath, """
            {"hooks":{"Stop":[
              {"hooks":[{"type":"command","command":"/opt/homebrew/Cellar/board/0.6.3/bin/board hook codex"}]},
              {"hooks":[{"type":"command","command":"/Users/x/agent-board/artifacts/osx-arm64/board hook codex"},{"type":"command","command":"keep-me"}]}
            ]}}
            """);

        var before = Run("doctor --out " + Path.Combine(home.Home, "d1.zip"), home.BoardHome, home: home.Home);
        Assert.Contains("codex has 2 different Board hooks", before.Stdout);

        var setup = Run("setup codex --apply", home.BoardHome, home: home.Home, env: new() { ["BOARD_SETUP_EXE"] = "/opt/homebrew/bin/board" });
        Assert.Equal(0, setup.ExitCode);
        Assert.Contains("pkill -f 'codex app-server'", setup.Stdout);

        var text = File.ReadAllText(hooksPath);
        Assert.DoesNotContain("Cellar", text);
        Assert.DoesNotContain("agent-board", text);
        Assert.Contains("keep-me", text);
        using var doc = JsonDocument.Parse(text);
        var stop = doc.RootElement.GetProperty("hooks").GetProperty("Stop");
        var commands = stop.EnumerateArray().SelectMany(g => g.GetProperty("hooks").EnumerateArray()).Select(h => h.GetProperty("command").GetString()).ToList();
        Assert.Equal(1, commands.Count(c => c!.EndsWith(" hook codex", StringComparison.Ordinal)));
        Assert.Contains("/opt/homebrew/bin/board hook codex", commands);

        var after = Run("doctor --out " + Path.Combine(home.Home, "d2.zip"), home.BoardHome, home: home.Home);
        Assert.DoesNotContain("different Board hooks", after.Stdout);
    }

    [Fact]
    public void Doctor_reports_hooks_that_stopped_while_mcp_reports_continue()
    {
        using var home = new TempHome();
        var start = DateTimeOffset.UtcNow.AddHours(-3);
        var events = Path.Combine(home.BoardHome, "events");
        Directory.CreateDirectory(events);
        File.WriteAllLines(Path.Combine(events, "c.ndjson"),
        [
            $$$"""{"v":1,"sessionId":"c","eventId":"c1","at":"{{{start:O}}}","via":"hook:codex","kind":"turn.started","data":{"client":"codex","turnId":"t1"}}""",
            $$$"""{"v":1,"sessionId":"c","eventId":"c2","at":"{{{start.AddMinutes(1):O}}}","via":"hook:codex","kind":"tool.started","data":{"client":"codex","turnId":"t1","toolName":"Bash"}}""",
            $$$"""{"v":1,"sessionId":"c","eventId":"c3","at":"{{{start.AddHours(2):O}}}","via":"mcp","kind":"update_status","data":{"message":"still going"}}"""
        ]);

        var result = Run("doctor --out " + Path.Combine(home.Home, "d.zip"), home.BoardHome, home: home.Home);
        Assert.Equal(0, result.ExitCode);
        Assert.Contains("codex hooks have not reported since", result.Stdout);
        Assert.Contains("pkill -f 'codex app-server'", result.Stdout);
    }

    [Fact]
    public void Doctor_packs_the_store_and_only_boards_own_config_entries()
    {
        using var home = new TempHome();
        Emit(home, """{"sessionId":"a","eventId":"a1","kind":"check_in","data":{"task":"watch","name":"Grok Diesel","client":"grok"}}""");
        var codex = Path.Combine(home.Home, ".codex");
        Directory.CreateDirectory(codex);
        File.WriteAllText(Path.Combine(codex, "hooks.json"),
            """{"hooks":{"Stop":[{"hooks":[{"type":"command","command":"/opt/homebrew/Cellar/board/0.6.3/bin/board hook codex"}]}]}}""");
        File.WriteAllText(Path.Combine(codex, "config.toml"), """
            api_key = "sk-secret-value"
            [mcp_servers.board]
            command = "/gone/board"
            args = ["mcp"]
            """);
        var zip = Path.Combine(home.Home, "out", "doctor.zip");

        var result = Run($"doctor --out {zip}", home.BoardHome, home: home.Home);
        Assert.Equal(0, result.ExitCode);
        Assert.Contains($"Wrote {zip}", result.Stdout);
        Assert.Contains("MISSING /opt/homebrew/Cellar/board/0.6.3/bin/board hook codex", result.Stdout);
        Assert.Contains("codex hooks calls /opt/homebrew/Cellar/board/0.6.3/bin/board, which does not exist", result.Stdout);
        Assert.Contains("MISSING /gone/board mcp", result.Stdout);

        using var archive = System.IO.Compression.ZipFile.OpenRead(zip);
        var names = archive.Entries.Select(e => e.FullName).ToList();
        Assert.Contains("doctor.txt", names);
        Assert.Contains("list.json", names);
        Assert.Contains("client-entries.txt", names);
        Assert.Contains(names, n => n.StartsWith("store/events/", StringComparison.Ordinal) && n.EndsWith(".ndjson", StringComparison.Ordinal));
        foreach (var entry in archive.Entries)
        {
            using var reader = new StreamReader(entry.Open());
            Assert.DoesNotContain("sk-secret-value", reader.ReadToEnd());
        }
    }

    [Fact]
    public void Grok_setup_preview_and_apply_preserve_existing_mcp()
    {
        using var home = new TempHome();
        var config = Path.Combine(home.Home, ".grok", "config.toml");
        Directory.CreateDirectory(Path.GetDirectoryName(config)!);
        File.WriteAllText(config, """
            [mcp_servers.other]
            command = "other-server"
            """);

        var preview = Run("setup grok", home.BoardHome, home: home.Home);
        Assert.Equal(0, preview.ExitCode);
        Assert.Contains("Preview only", preview.Stdout);
        Assert.DoesNotContain("mcp_servers.board", File.ReadAllText(config));

        Assert.Equal(0, Run("setup grok --apply", home.BoardHome, home: home.Home).ExitCode);
        Assert.Equal(0, Run("setup grok --apply", home.BoardHome, home: home.Home).ExitCode);
        var text = File.ReadAllText(config);
        Assert.Contains("other-server", text);
        Assert.Contains("board", text);
        var hooksPath = Path.Combine(home.Home, ".grok", "hooks", "board.json");
        Assert.True(File.Exists(hooksPath));

        File.WriteAllText(hooksPath, File.ReadAllText(hooksPath).Replace(" hook grok", " hook grok").Replace("hook grok", "hook grok"));
        var rewritten = File.ReadAllText(hooksPath);
        rewritten = System.Text.RegularExpressions.Regex.Replace(rewritten, @"[^""]+ hook grok", "/tmp/old-board hook grok");
        File.WriteAllText(hooksPath, rewritten);
        Assert.Equal(0, Run("setup grok --apply", home.BoardHome, home: home.Home).ExitCode);
        var updated = File.ReadAllText(hooksPath);
        Assert.DoesNotContain("/tmp/old-board hook grok", updated);
        Assert.Equal(12, Count(updated, "hook grok"));
    }

    [Fact]
    public void Grok_client_wins_over_claude_compat_hooks_and_uses_session_title()
    {
        using var home = new TempHome();
        var metaDir = Path.Combine(home.Home, ".grok", "agent-host", "sessions", "grok-1");
        Directory.CreateDirectory(metaDir);
        File.WriteAllText(Path.Combine(metaDir, "meta.json"), """{"sessionId":"grok-1","title":"Agent Board layout"}""");

        Emit(home, """{"sessionId":"grok-1","eventId":"g1","kind":"session.started","data":{"client":"grok"}}""");
        Emit(home, """{"sessionId":"grok-1","eventId":"c1","kind":"tool.started","data":{"client":"claude","toolName":"read_file"}}""");

        var json = Run("list --json", home.BoardHome, home: home.Home);
        using var doc = JsonDocument.Parse(json.Stdout);
        var session = doc.RootElement.GetProperty("sessions")[0];
        Assert.Equal("grok", session.GetProperty("client").GetString());
        Assert.Equal("Agent Board layout", session.GetProperty("name").GetString());
    }

    [Fact]
    public void Codex_setup_preview_and_apply_preserve_existing_mcp()
    {
        using var home = new TempHome();
        var hooks = Path.Combine(home.Home, ".codex", "hooks.json");
        var config = Path.Combine(home.Home, ".codex", "config.toml");
        Directory.CreateDirectory(Path.GetDirectoryName(hooks)!);
        File.WriteAllText(hooks, """
            {
              "hooks": {
                "SessionStart": [
                  { "hooks": [ { "type": "command", "command": "echo keep-me" } ] }
                ]
              }
            }
            """);
        File.WriteAllText(config, """
            [mcp_servers.other]
            command = "other-server"
            """);

        var preview = Run("setup codex", home.BoardHome, home: home.Home);
        Assert.Equal(0, preview.ExitCode);
        Assert.Contains("Preview only", preview.Stdout);
        Assert.DoesNotContain("hook codex", File.ReadAllText(hooks));
        Assert.DoesNotContain("mcp_servers.board", File.ReadAllText(config));

        Assert.Equal(0, Run("setup codex --apply", home.BoardHome, home: home.Home).ExitCode);
        Assert.Equal(0, Run("setup codex --apply", home.BoardHome, home: home.Home).ExitCode);
        var hookText = File.ReadAllText(hooks);
        var configText = File.ReadAllText(config);
        Assert.Contains("keep-me", hookText);
        Assert.Contains("other-server", configText);
        Assert.Contains("board", configText);
        Assert.Equal(12, Count(hookText, "hook codex"));
    }

    [Fact]
    public void Grok_setup_apply_creates_mcp_servers_when_missing()
    {
        using var home = new TempHome();
        var config = Path.Combine(home.Home, ".grok", "config.toml");
        Directory.CreateDirectory(Path.GetDirectoryName(config)!);
        File.WriteAllText(config, """
            [cli]
            channel = "stable"
            """);

        var apply = Run("setup grok --apply", home.BoardHome, home: home.Home);
        Assert.Equal(0, apply.ExitCode);
        var text = File.ReadAllText(config);
        Assert.Contains("channel", text);
        Assert.Contains("mcp_servers", text);
        Assert.Contains("board", text);
    }

    static string State(TempHome home) => StateOf(home, sessionId: null);

    static string StateOf(TempHome home, string? sessionId)
    {
        var json = Run("list --json", home.BoardHome);
        using var doc = JsonDocument.Parse(json.Stdout);
        foreach (var session in doc.RootElement.GetProperty("sessions").EnumerateArray())
        {
            if (sessionId is null || session.GetProperty("sessionId").GetString() == sessionId)
                return session.GetProperty("state").GetString()!;
        }

        throw new InvalidOperationException($"session {sessionId} was not listed");
    }

    static CliResult Emit(TempHome home, string json) => Run("emit", home.BoardHome, stdin: json);

    static readonly Encoding Utf8 = new UTF8Encoding(encoderShouldEmitUTF8Identifier: false);

    static CliResult Run(string args, string? boardHome = null, string? stdin = null, string? home = null, Dictionary<string, string>? env = null, bool noBuild = false)
    {
        var psi = new ProcessStartInfo
        {
            FileName = "dotnet",
            RedirectStandardInput = true,
            RedirectStandardOutput = true,
            RedirectStandardError = true,
            UseShellExecute = false,
            StandardInputEncoding = Utf8,
            StandardOutputEncoding = Utf8,
            StandardErrorEncoding = Utf8
        };
        psi.ArgumentList.Add("run");
        if (noBuild)
            psi.ArgumentList.Add("--no-build");
        psi.ArgumentList.Add("--file");
        psi.ArgumentList.Add(BoardFile());
        psi.ArgumentList.Add("--");
        foreach (var part in SplitArgs(args))
            psi.ArgumentList.Add(part);
        if (boardHome is not null)
            psi.Environment["BOARD_HOME"] = boardHome;
        if (home is not null)
            psi.Environment["HOME"] = home;
        if (env is not null)
        {
            foreach (var pair in env)
                psi.Environment[pair.Key] = pair.Value;
        }

        using var process = Process.Start(psi)!;
        if (stdin is not null)
            process.StandardInput.Write(stdin);
        process.StandardInput.Close();
        var stdout = process.StandardOutput.ReadToEnd();
        var stderr = process.StandardError.ReadToEnd();
        process.WaitForExit();
        return new CliResult(process.ExitCode, stdout, stderr);
    }

    static string CurrentVersion() =>
        File.ReadAllText(Path.Combine(Path.GetDirectoryName(BoardFile())!, "VERSION")).Trim();

    static string BoardFile()
    {
        var dir = new DirectoryInfo(AppContext.BaseDirectory);
        while (dir is not null)
        {
            var candidate = Path.Combine(dir.FullName, "board.cs");
            if (File.Exists(candidate))
                return candidate;
            dir = dir.Parent;
        }

        throw new FileNotFoundException("board.cs not found");
    }

    static IEnumerable<string> SplitArgs(string args)
    {
        var current = new System.Text.StringBuilder();
        var quoted = false;
        foreach (var c in args)
        {
            if (c == '"')
            {
                quoted = !quoted;
                continue;
            }

            if (!quoted && char.IsWhiteSpace(c))
            {
                if (current.Length > 0)
                {
                    yield return current.ToString();
                    current.Clear();
                }
                continue;
            }

            current.Append(c);
        }

        if (current.Length > 0)
            yield return current.ToString();
    }

    static int Count(string text, string value)
    {
        var count = 0;
        for (var i = 0; (i = text.IndexOf(value, i, StringComparison.Ordinal)) >= 0; i += value.Length)
            count++;
        return count;
    }

    sealed record CliResult(int ExitCode, string Stdout, string Stderr);

    sealed class TempHome : IDisposable
    {
        public string Root { get; } = Path.Combine(Path.GetTempPath(), "board-test-" + Guid.NewGuid().ToString("n"));
        public string Home => Path.Combine(Root, "home");
        public string BoardHome => Path.Combine(Root, "store");

        public TempHome()
        {
            Directory.CreateDirectory(Home);
            Directory.CreateDirectory(BoardHome);
        }

        public void Dispose()
        {
            try { Directory.Delete(Root, recursive: true); } catch { }
        }
    }
}
