using Hex1b;
using Hex1b.Automation;
using Hex1b.Input;
using Hex1b.Theming;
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

    public static async Task<string> CaptureAsync(int width = 110, int height = 36)
    {
        var store = new BoardStore();
        var state = new DashState();
        await using var terminal = Hex1bTerminal.CreateBuilder()
            .WithHeadless()
            .WithDimensions(width, height)
            .WithHex1bApp(ctx => Build(ctx, store, state))
            .Build();

        var run = terminal.RunAsync();
        var auto = new Hex1bTerminalAutomator(terminal, TimeSpan.FromSeconds(5));
        await auto.WaitUntilTextAsync("AGENT BOARD");
        using var snapshot = auto.CreateSnapshot();
        var text = snapshot.GetScreenText();
        await auto.KeyAsync(Hex1bKey.Q);
        await run;
        return text;
    }

    static Hex1bWidget Build(RootContext ctx, BoardStore store, DashState state)
    {
        var view = Replay.Build(store);
        var live = Replay.Live(view.Sessions);
        var sessions = Order(live, state.Stable);
        if (sessions.Count == 0)
        {
            return ctx.Border(v =>
            [
                v.Text("AGENT BOARD"),
                v.Text("No sessions yet."),
                v.Text("Connect a client: board setup grok"),
                v.Text("Or send a first report: board emit"),
                v.Text("Q quit")
            ]).Title(" empty board ").InputBindings(b =>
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

        return ctx.VStack(v =>
        {
            var children = new List<Hex1bWidget>
            {
                v.InfoBar(bar =>
                [
                    bar.Section("AGENT BOARD", Hex1bColor.Black, Hex1bColor.Cyan),
                    bar.Divider("  "),
                    bar.Section($"{need} need you", Hex1bColor.Black, need > 0 ? Hex1bColor.Yellow : Hex1bColor.Gray),
                    bar.Divider("  "),
                    bar.Section($"{working} working", Hex1bColor.Black, Hex1bColor.Cyan),
                    bar.Divider("  "),
                    bar.Section($"{ready} ready", Hex1bColor.Black, Hex1bColor.Green),
                    bar.Divider("  "),
                    bar.Section($"{(state.Cards ? "cards" : "list")} · {(state.Stable ? "stable" : "missions")}")
                ]),
                v.Text("V cards/list   M stable/missions   N visit   J jump   D discover   L link   Enter details   Q quit").Ellipsis()
            };

            if (state.Stable && need > 0)
            {
                var strip = string.Join("   ", live
                    .Where(s => Replay.Section(s) == "Needs You")
                    .OrderBy(AttentionRank)
                    .ThenBy(s => s.Slot)
                    .Select(s => $"{s.Slot} {Replay.PrimaryLabel(s)}"));
                children.Add(v.ThemePanel(
                    theme => theme.Set(GlobalTheme.ForegroundColor, Hex1bColor.Yellow),
                    v.Text("NEEDS YOU  →  " + strip).Ellipsis()));
            }

            if (state.Details)
                children.Add(BuildDetails(v, selected));
            else if (state.Cards)
                children.Add(v.VScrollPanel(BuildCards(v, sessions, selected, state.Stable)));
            else
                children.Add(v.VScrollPanel(BuildList(v, sessions, selected, state.Stable)));

            return children.ToArray();
        }).InputBindings(b => BindBoard(b, sessions, state, selected));
    }

    static Hex1bWidget BuildCards(WidgetContext<VStackWidget> ctx, List<SessionState> sessions, SessionState selected, bool stable)
    {
        if (stable)
        {
            return ctx.WrapPanel(w => sessions.Select(session => Card(w, session, session.SessionId == selected.SessionId)).ToArray());
        }

        return ctx.VStack(v =>
        {
            var children = new List<Hex1bWidget>();
            string? section = null;
            var group = new List<SessionState>();
            foreach (var session in sessions)
            {
                var next = Replay.Section(session);
                if (section is not null && next != section)
                {
                    children.Add(v.Text(section.ToUpperInvariant()));
                    var cards = group.ToList();
                    children.Add(v.WrapPanel(w => cards.Select(s => Card(w, s, s.SessionId == selected.SessionId)).ToArray()));
                    group.Clear();
                }

                section = next;
                group.Add(session);
            }

            if (section is not null)
            {
                children.Add(v.Text(section.ToUpperInvariant()));
                var cards = group.ToList();
                children.Add(v.WrapPanel(w => cards.Select(s => Card(w, s, s.SessionId == selected.SessionId)).ToArray()));
            }

            return children.ToArray();
        });
    }

    static Hex1bWidget Card(WidgetContext<WrapPanelWidget> ctx, SessionState session, bool selected)
    {
        var label = Replay.PrimaryLabel(session);
        var color = StateColor(label);
        var title = $"{(selected ? "> " : "")}{session.Slot}  {label}";
        return ctx.ThemePanel(
            theme => theme
                .Set(GlobalTheme.ForegroundColor, color)
                .Set(BorderTheme.BorderColor, selected ? Hex1bColor.White : color)
                .Set(BorderTheme.TitleColor, selected ? Hex1bColor.White : color)
                .Set(ProgressTheme.FilledForegroundColor, color)
                .Set(SpinnerTheme.ForegroundColor, color),
            ctx.Border(card =>
            {
                var summary = Replay.SummaryLine(session);
                var summaryLine = string.Equals(summary, Replay.DisplayName(session), StringComparison.Ordinal)
                    ? ""
                    : summary;
                Hex1bWidget meter;
                if (session.ProgressCurrent is not null && session.ProgressTotal is not null)
                    meter = card.Progress(session.ProgressCurrent.Value, 0, session.ProgressTotal.Value);
                else if (session.ProgressCurrent is not null)
                    meter = card.Text(Progress(session));
                else if (label == "WORKING")
                    meter = card.HStack(h => [h.Spinner(), h.Text(" working")]);
                else
                    meter = card.Text("");

                return
                [
                    card.Text($"{session.Client ?? "agent"}  ·  {Age(session)}").Ellipsis(),
                    card.Text(Replay.DisplayName(session)).Ellipsis(),
                    card.Text(summaryLine).Ellipsis(),
                    meter
                ];
            }).Title(title).FixedWidth(34).FixedHeight(6)
        ).FixedWidth(34).FixedHeight(6);
    }

    static Hex1bWidget BuildList(WidgetContext<VStackWidget> ctx, List<SessionState> sessions, SessionState selected, bool stable)
    {
        return ctx.VStack(v =>
        {
            var children = new List<Hex1bWidget>();
            string? section = null;
            foreach (var session in sessions)
            {
                if (!stable)
                {
                    var next = Replay.Section(session);
                    if (next != section)
                    {
                        section = next;
                        children.Add(v.Text(section.ToUpperInvariant()));
                    }
                }

                var label = Replay.PrimaryLabel(session);
                var mark = session.SessionId == selected.SessionId ? ">" : " ";
                var line = $"{mark} ● [{session.Slot}] {label,-8} {session.Client ?? "-",-8} {Replay.DisplayName(session)}  {Replay.SummaryLine(session)}  {Age(session)}";
                children.Add(v.ThemePanel(
                    theme => theme.Set(GlobalTheme.ForegroundColor, StateColor(label)),
                    v.Text(line).Ellipsis()));
            }

            return children.ToArray();
        });
    }

    static Hex1bWidget BuildDetails(WidgetContext<VStackWidget> ctx, SessionState selected)
    {
        return ctx.Border(d =>
        {
            var lines = new List<Hex1bWidget>
            {
                d.Text($"Slot {selected.Slot}  {Replay.PrimaryLabel(selected)}"),
                d.Text($"Name     {Replay.DisplayName(selected)}").Ellipsis()
            };
            if (!string.IsNullOrWhiteSpace(selected.Name) && selected.Name != selected.ConversationName)
                lines.Add(d.Text($"Check-in {selected.Name}").Ellipsis());
            lines.Add(d.Text($"Client   {selected.Client ?? "-"}"));
            lines.Add(d.Text($"Task     {selected.Task ?? "-"}").Ellipsis());
            lines.Add(d.Text($"Project  {selected.Project ?? "-"}").Ellipsis());
            lines.Add(d.Text($"Latest   {selected.Message ?? "-"}").Wrap());
            lines.Add(d.Text($"Progress {Progress(selected)}"));
            lines.Add(d.Text($"Age      {Age(selected)}"));
            lines.Add(d.Text($"Session  {selected.SessionId}").Ellipsis());
            foreach (var request in selected.Requests)
            {
                var tag = request.Earlier ? "earlier" : request.Blocking ? "blocking" : "question";
                lines.Add(d.Text($"  [{tag}] {request.Question}").Wrap());
                if (!string.IsNullOrWhiteSpace(request.Recommendation))
                    lines.Add(d.Text($"    rec: {request.Recommendation}").Wrap());
            }

            return lines.ToArray();
        }).Title(" details ");
    }

    static Hex1bWidget BuildPicker(RootContext ctx, DashState state, SessionState selected)
    {
        if (state.PaneIndex >= state.Panes.Count)
            state.PaneIndex = Math.Max(0, state.Panes.Count - 1);

        return ctx.Border(v =>
        {
            var lines = new List<Hex1bWidget>
            {
                v.Text(state.LinkOnConfirm ? $"Link slot {selected.Slot} to a Ghostty pane" : "Ghostty panes"),
                v.Text("Enter confirm   Esc cancel   U unlink   R refresh")
            };
            if (state.Panes.Count == 0)
                lines.Add(v.Text("No Ghostty panes found. Switch manually."));
            for (var i = 0; i < state.Panes.Count; i++)
            {
                var pane = state.Panes[i];
                var mark = i == state.PaneIndex ? ">" : " ";
                lines.Add(v.Text($"{mark} {pane.Device}  {pane.Title}  pid {pane.Pid}").Ellipsis());
            }

            return lines.ToArray();
        }).Title(" panes ").InputBindings(b =>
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

    static void BindBoard(InputBindingsBuilder b, List<SessionState> sessions, DashState state, SessionState selected)
    {
        b.Key(Hex1bKey.Q).Action(c => c.RequestStop(), "Quit");
        b.Key(Hex1bKey.DownArrow).Action(() => state.Selected++, "Next");
        b.Key(Hex1bKey.UpArrow).Action(() => state.Selected--, "Prev");
        b.Key(Hex1bKey.Enter).Action(() => state.Details = !state.Details, "Details");
        b.Key(Hex1bKey.Escape).Action(() => state.Details = false, "Back");
        b.Key(Hex1bKey.V).Action(() => state.Cards = !state.Cards, "View");
        b.Key(Hex1bKey.M).Action(() => state.Stable = !state.Stable, "Mode");
        b.Key(Hex1bKey.N).Action(() => CycleNeed(sessions, state), "Visit");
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
    }

    static Hex1bColor StateColor(string label) => label switch
    {
        "BLOCKED" => Hex1bColor.FromRgb(255, 80, 80),
        "QUESTION" => Hex1bColor.Yellow,
        "APPROVAL" => Hex1bColor.Magenta,
        "FAILED" => Hex1bColor.Red,
        "READY" => Hex1bColor.Green,
        "WORKING" => Hex1bColor.Cyan,
        "IDLE" or "DETECTED" => Hex1bColor.Gray,
        _ => Hex1bColor.White
    };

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
        var visit = sessions.Select((s, i) => (s, i))
            .Where(x => Replay.Section(x.s) == "Needs You" || Replay.PrimaryLabel(x.s) == "IDLE")
            .OrderBy(x => Replay.Section(x.s) == "Needs You" ? 0 : 1)
            .ThenBy(x => AttentionRank(x.s))
            .ThenBy(x => x.s.Slot)
            .ToList();
        if (visit.Count == 0)
            return;
        var current = visit.FindIndex(x => x.i == state.Selected);
        state.Selected = visit[(current + 1) % visit.Count].i;
        state.SelectedSessionId = sessions[state.Selected].SessionId;
        Navigation.JumpSession(sessions[state.Selected]);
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
            return "-";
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
