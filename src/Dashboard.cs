using Hex1b;
using Hex1b.Input;
using Hex1b.Widgets;

internal static class Dashboard
{
    public static async Task<int> RunAsync()
    {
        var store = new BoardStore();
        var prefs = store.ReadUi();
        var state = new DashState
        {
            Cards = prefs.View != "list",
            Stable = prefs.Mode != "missions"
        };

        Hex1bApp? app = null;
        using var refresh = new PeriodicTimer(TimeSpan.FromSeconds(1));
        var refreshLoop = Task.Run(async () =>
        {
            try
            {
                while (await refresh.WaitForNextTickAsync())
                    app?.Invalidate();
            }
            catch (OperationCanceledException)
            {
            }
        });

        await using var terminal = Hex1bTerminal.CreateBuilder()
            .WithHex1bApp(
                _ => { },
                captured =>
                {
                    app = captured;
                    return ctx => Build(ctx, store, state);
                })
            .Build();
        await terminal.RunAsync();
        refresh.Dispose();
        try { await refreshLoop; } catch { }
        store.WriteUi(new UiPrefs
        {
            View = state.Cards ? "cards" : "list",
            Mode = state.Stable ? "stable" : "missions"
        });
        return 0;
    }

    static Hex1bWidget Build(RootContext ctx, BoardStore store, DashState state)
    {
        var view = Replay.Build(store);
        var live = Replay.Live(view.Sessions);
        var sessions = Order(live, state.Stable);
        if (sessions.Count == 0)
        {
            return ctx.VStack(v =>
            [
                v.Text("AGENT BOARD"),
                v.Text("No sessions yet."),
                v.Text("Connect a client: board setup grok"),
                v.Text("Or send a first report: board emit"),
                v.Text("Q quit")
            ]).InputBindings(b =>
            {
                b.Key(Hex1bKey.Q).Action(c => c.RequestStop(), "Quit");
            });
        }

        if (!string.IsNullOrWhiteSpace(state.SelectedSessionId))
        {
            var keep = sessions.FindIndex(s => s.SessionId == state.SelectedSessionId);
            if (keep >= 0)
                state.Selected = keep;
        }

        if (state.Selected >= sessions.Count)
            state.Selected = sessions.Count - 1;
        if (state.Selected < 0)
            state.Selected = 0;

        var selected = sessions[state.Selected];
        state.SelectedSessionId = selected.SessionId;

        if (state.Picker)
            return BuildPicker(ctx, state, selected);
        var need = live.Count(s => Replay.Section(s) == "Needs You");
        var working = live.Count(s => Replay.PrimaryLabel(s) == "WORKING");
        var ready = live.Count(s => Replay.PrimaryLabel(s) == "READY");
        var header = $"AGENT BOARD   {need} need you · {working} working · {ready} ready   {(state.Cards ? "cards" : "list")} · {(state.Stable ? "stable" : "missions")}";

        var lines = new List<string> { header, "V cards/list   M stable/missions   N next   J jump   D discover   L link   Enter details   Q quit" };
        if (state.Stable && need > 0)
        {
            var strip = string.Join("   ", live
                .Where(s => Replay.Section(s) == "Needs You")
                .OrderBy(AttentionRank)
                .ThenBy(s => s.Slot)
                .Select(s => $"{s.Slot} {Replay.PrimaryLabel(s)}"));
            lines.Add("NEEDS YOU  →  " + strip);
        }

        if (state.Details)
        {
            lines.Add("");
            lines.Add($"Slot {selected.Slot}  {Replay.PrimaryLabel(selected)}");
            lines.Add($"Name     {Replay.DisplayName(selected)}");
            if (!string.IsNullOrWhiteSpace(selected.Name) && selected.Name != selected.ConversationName)
                lines.Add($"Check-in {selected.Name}");
            lines.Add($"Client   {selected.Client ?? "-"}");
            lines.Add($"Task     {selected.Task ?? "-"}");
            lines.Add($"Project  {selected.Project ?? "-"}");
            lines.Add($"Latest   {selected.Message ?? "-"}");
            lines.Add($"Session  {selected.SessionId}");
            foreach (var request in selected.Requests)
            {
                var tag = request.Earlier ? "earlier" : request.Blocking ? "blocking" : "question";
                lines.Add($"  [{tag}] {request.Question}");
                if (!string.IsNullOrWhiteSpace(request.Recommendation))
                    lines.Add($"    rec: {request.Recommendation}");
            }
        }
        else if (state.Cards)
        {
            lines.Add("");
            foreach (var session in sessions)
            {
                var mark = session.SessionId == selected.SessionId ? ">" : " ";
                lines.Add($"{mark} ┌─ {session.Slot}  {Replay.PrimaryLabel(session)} ─────────");
                lines.Add($"  │ {session.Client ?? "agent"}  ·  {Age(session)}");
                lines.Add($"  │ {Replay.DisplayName(session)}");
                var summary = Replay.SummaryLine(session);
                if (!string.Equals(summary, Replay.DisplayName(session), StringComparison.Ordinal))
                    lines.Add($"  │ {summary}");
                lines.Add($"  │ {Progress(session)}");
                lines.Add("  └────────────────────────");
            }
        }
        else
        {
            string? section = null;
            foreach (var session in sessions)
            {
                if (!state.Stable)
                {
                    var next = Replay.Section(session);
                    if (next != section)
                    {
                        section = next;
                        lines.Add("");
                        lines.Add(section.ToUpperInvariant());
                    }
                }

                var mark = session.SessionId == selected.SessionId ? ">" : " ";
                lines.Add($"{mark} [{session.Slot}] {Replay.PrimaryLabel(session),-8} {session.Client ?? "-",-8} {Replay.DisplayName(session)}  {Replay.SummaryLine(session)}  {Age(session)}");
            }
        }

        var children = lines.Select(line => ctx.Text(line)).ToArray();
        return ctx.VStack(_ => children).InputBindings(b =>
        {
            b.Key(Hex1bKey.Q).Action(c => c.RequestStop(), "Quit");
            b.Key(Hex1bKey.DownArrow).Action(() => state.Selected++, "Next");
            b.Key(Hex1bKey.UpArrow).Action(() => state.Selected--, "Prev");
            b.Key(Hex1bKey.Enter).Action(() => state.Details = !state.Details, "Details");
            b.Key(Hex1bKey.Escape).Action(() => state.Details = false, "Back");
            b.Key(Hex1bKey.V).Action(() => state.Cards = !state.Cards, "View");
            b.Key(Hex1bKey.M).Action(() => state.Stable = !state.Stable, "Mode");
            b.Key(Hex1bKey.N).Action(() => CycleNeed(sessions, state), "Needs you");
            b.Key(Hex1bKey.J).Action(() => Navigation.JumpSession(selected), "Jump");
            b.Key(Hex1bKey.Spacebar).Action(() => Navigation.JumpSession(selected), "Jump");
            b.Key(Hex1bKey.D).Action(() =>
            {
                state.Panes = Navigation.Discover();
                state.Picker = true;
                state.LinkOnConfirm = false;
                state.PaneIndex = 0;
            }, "Discover");
            b.Key(Hex1bKey.L).Action(() =>
            {
                state.Panes = Navigation.Discover();
                state.Picker = true;
                state.LinkOnConfirm = true;
                state.PaneIndex = 0;
            }, "Link");
            for (var slot = 1; slot <= 9; slot++)
            {
                var chosen = slot;
                b.Key(DigitKey(chosen)).Action(() =>
                {
                    var index = sessions.FindIndex(s => s.Slot == chosen);
                    if (index >= 0)
                        state.Selected = index;
                }, "Slot");
            }
        });
    }

    static Hex1bWidget BuildPicker(RootContext ctx, DashState state, SessionState selected)
    {
        if (state.PaneIndex >= state.Panes.Count)
            state.PaneIndex = Math.Max(0, state.Panes.Count - 1);
        var lines = new List<string>
        {
            state.LinkOnConfirm ? $"Link slot {selected.Slot} to a Ghostty pane" : "Ghostty panes",
            "Enter confirm   Esc cancel   U unlink   R refresh"
        };
        if (state.Panes.Count == 0)
            lines.Add("No Ghostty panes found. Switch manually.");
        for (var i = 0; i < state.Panes.Count; i++)
        {
            var pane = state.Panes[i];
            var mark = i == state.PaneIndex ? ">" : " ";
            lines.Add($"{mark} {pane.Device}  {pane.Title}  pid {pane.Pid}");
        }

        var children = lines.Select(line => ctx.Text(line)).ToArray();
        return ctx.VStack(_ => children).InputBindings(b =>
        {
            b.Key(Hex1bKey.Escape).Action(() => state.Picker = false, "Cancel");
            b.Key(Hex1bKey.DownArrow).Action(() => state.PaneIndex++, "Next");
            b.Key(Hex1bKey.UpArrow).Action(() => state.PaneIndex--, "Prev");
            b.Key(Hex1bKey.R).Action(() => state.Panes = Navigation.Discover(), "Refresh");
            b.Key(Hex1bKey.U).Action(() => Navigation.Unlink(selected.SessionId), "Unlink");
            b.Key(Hex1bKey.Enter).Action(() =>
            {
                if (state.PaneIndex < 0 || state.PaneIndex >= state.Panes.Count)
                    return;
                var pane = state.Panes[state.PaneIndex];
                if (state.LinkOnConfirm && !Navigation.Link(selected.SessionId, pane))
                    return;
                if (pane.TerminalId is { } id)
                    Navigation.FocusGhostty(id);
                state.Picker = false;
            }, "Confirm");
        });
    }

    static Hex1bKey DigitKey(int slot) => slot switch
    {
        1 => Hex1bKey.D1,
        2 => Hex1bKey.D2,
        3 => Hex1bKey.D3,
        4 => Hex1bKey.D4,
        5 => Hex1bKey.D5,
        6 => Hex1bKey.D6,
        7 => Hex1bKey.D7,
        8 => Hex1bKey.D8,
        _ => Hex1bKey.D9
    };

    static List<SessionState> Order(List<SessionState> sessions, bool stable)
    {
        if (stable)
            return sessions.OrderBy(s => s.Slot).ToList();
        return sessions
            .OrderBy(s => SectionRank(Replay.Section(s)))
            .ThenBy(AttentionRank)
            .ThenBy(s => s.Slot)
            .ToList();
    }

    static int SectionRank(string section) => section switch
    {
        "Needs You" => 0,
        "Working" => 1,
        "Ready for Review" => 2,
        "Other Sessions" => 3,
        _ => 4
    };

    static int AttentionRank(SessionState session) => Replay.PrimaryLabel(session) switch
    {
        "BLOCKED" => 0,
        "APPROVAL" => 1,
        "QUESTION" => 2,
        "FAILED" => 3,
        _ => 9
    };

    static void CycleNeed(List<SessionState> sessions, DashState state)
    {
        var need = sessions.Select((s, i) => (s, i)).Where(x => Replay.Section(x.s) == "Needs You").ToList();
        if (need.Count == 0)
            return;
        var current = need.FindIndex(x => x.i == state.Selected);
        state.Selected = need[(current + 1) % need.Count].i;
    }

    static string Age(SessionState session)
    {
        var span = DateTimeOffset.UtcNow - Replay.AgeAnchor(session);
        if (span.TotalMinutes < 1)
            return $"{Math.Max(0, (int)span.TotalSeconds)}s";
        if (span.TotalHours < 1)
            return $"{(int)span.TotalMinutes}m";
        return $"{(int)span.TotalHours}h";
    }

    static string Progress(SessionState session)
    {
        if (session.ProgressCurrent is null)
            return "";
        if (session.ProgressTotal is null)
            return $"{session.ProgressCurrent} {session.ProgressUnits}".Trim();
        return $"{session.ProgressCurrent}/{session.ProgressTotal} {session.ProgressUnits}".Trim();
    }

    sealed class DashState
    {
        public bool Cards = true;
        public bool Stable = true;
        public bool Details;
        public bool Picker;
        public bool LinkOnConfirm;
        public int Selected;
        public int PaneIndex;
        public string? SelectedSessionId;
        public List<DetectedPane> Panes = [];
    }
}
