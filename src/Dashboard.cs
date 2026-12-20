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
        var sessions = Order(view.Sessions, state.Stable);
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

        if (state.Selected >= sessions.Count)
            state.Selected = sessions.Count - 1;
        if (state.Selected < 0)
            state.Selected = 0;

        var selected = sessions[state.Selected];
        var need = view.Sessions.Count(s => Replay.Section(s) == "Needs You");
        var working = view.Sessions.Count(s => Replay.PrimaryLabel(s) == "WORKING");
        var ready = view.Sessions.Count(s => Replay.PrimaryLabel(s) == "READY");
        var header = $"AGENT BOARD   {need} need you · {working} working · {ready} ready   {(state.Cards ? "cards" : "list")} · {(state.Stable ? "stable" : "missions")}";

        var lines = new List<string> { header, "V cards/list   M stable/missions   N next   J jump   Enter details   Q quit" };
        if (state.Stable && need > 0)
        {
            var strip = string.Join("   ", view.Sessions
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
            lines.Add($"Name     {selected.Name ?? "-"}");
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
                lines.Add($"  │ {Replay.SummaryLine(session)}");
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
                lines.Add($"{mark} [{session.Slot}] {Replay.PrimaryLabel(session),-8} {session.Client ?? "-",-8} {Replay.SummaryLine(session)}  {Age(session)}");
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
        });
    }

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
        public int Selected;
    }
}
