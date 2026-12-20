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
            Stable = prefs.Mode != "missions",
            SplashDone = false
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
                options => options.EnableMouse = true,
                captured =>
                {
                    app = captured;
                    state.Invalidate = () => captured.Invalidate();
                    return ctx => BuildInteractive(ctx, store, state);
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
        var state = new DashState
        {
            SplashDone = Environment.GetEnvironmentVariable("BOARD_UI_SPLASH") != "1"
        };
        await using var terminal = Hex1bTerminal.CreateBuilder()
            .WithHeadless()
            .WithDimensions(width, height)
            .WithHex1bApp(
                options => options.EnableMouse = true,
                ctx => BuildInteractive(ctx, store, state))
            .Build();
        state.LayoutWidth = width;
        state.LayoutHeight = height;
        state.FixedLayoutSize = true;

        var run = terminal.RunAsync();
        var auto = new Hex1bTerminalAutomator(terminal, TimeSpan.FromSeconds(8));
        if (!state.SplashDone)
        {
            await auto.WaitUntilTextAsync("PRESS ANY KEY");
            await auto.WaitUntilTextAsync("FOUND", TimeSpan.FromSeconds(4));
            await Task.Delay(2000);
            if (Environment.GetEnvironmentVariable("BOARD_UI_SPLASH_HOLD") != "1")
            {
                await auto.KeyAsync(Hex1bKey.Spacebar);
                await auto.WaitUntilTextAsync("cards · stable");
            }
        }
        else
        {
            await auto.WaitUntilTextAsync("AGENT BOARD");
        }
        if (int.TryParse(Environment.GetEnvironmentVariable("BOARD_UI_CLICK"), out var clickSlot))
        {
            using var before = auto.CreateSnapshot();
            var beforeText = before.GetScreenText();
            if (FindText(beforeText, $"{SlotTitle(clickSlot)}  ") is { } point)
                await auto.ClickAtAsync(point.X + 1, point.Y + 2, MouseButton.Left);
            await auto.WaitUntilTextAsync($"▸ {SlotTitle(clickSlot)}", TimeSpan.FromSeconds(2));
        }

        if (Environment.GetEnvironmentVariable("BOARD_UI_DETAILS") == "1")
        {
            await auto.KeyAsync(Hex1bKey.Enter);
            await auto.WaitUntilTextAsync("details", TimeSpan.FromSeconds(2));
        }

        if (Environment.GetEnvironmentVariable("BOARD_UI_PLACE_ESC") == "1")
        {
            await auto.KeyAsync(Hex1bKey.P);
            await auto.WaitUntilTextAsync("place in slot", TimeSpan.FromSeconds(2));
            await auto.EscapeAsync();
            await auto.WaitUntilTextAsync("[J] jump", TimeSpan.FromSeconds(2));
        }

        if (Environment.GetEnvironmentVariable("BOARD_UI_DOWN") == "1")
        {
            await auto.KeyAsync(Hex1bKey.DownArrow);
            var columns = CardColumns(state);
            await auto.WaitUntilTextAsync($"▸ {SlotTitle(1 + columns)}", TimeSpan.FromSeconds(2));
        }

        if (Environment.GetEnvironmentVariable("BOARD_UI_HELP") == "1")
        {
            await auto.TypeAsync("?");
            await auto.WaitUntilTextAsync("Kaizenio, Inc.", TimeSpan.FromSeconds(2));
            if (Environment.GetEnvironmentVariable("BOARD_UI_HELP_ESC") == "1")
            {
                await auto.EscapeAsync();
                await auto.WaitUntilTextAsync("[?] help", TimeSpan.FromSeconds(2));
            }
        }

        using var snapshot = auto.CreateSnapshot();
        var text = snapshot.GetScreenText();
        if (!state.SplashDone)
        {
            await auto.KeyAsync(Hex1bKey.Spacebar);
            await auto.WaitUntilTextAsync("cards · stable", TimeSpan.FromSeconds(2));
        }

        await auto.KeyAsync(Hex1bKey.Q);
        await run;
        return text;
    }

    static (int X, int Y)? FindText(string screen, string needle)
    {
        var lines = screen.Replace("\r", "", StringComparison.Ordinal).Split('\n');
        for (var y = 0; y < lines.Length; y++)
        {
            var x = lines[y].IndexOf(needle, StringComparison.Ordinal);
            if (x >= 0)
                return (x, y);
        }

        return null;
    }

    static Hex1bWidget BuildInteractive(RootContext ctx, BoardStore store, DashState state) =>
        Build(ctx, store, state);

    static Hex1bWidget WithoutCardKeys<TParent>(WidgetContext<TParent> ctx, Hex1bWidget child)
        where TParent : Hex1bWidget
        => ctx.InputOverride(child).Override<InteractableWidget>(b =>
        {
            b.Remove(Hex1bKey.Enter, Hex1bModifiers.None);
            b.Remove(Hex1bKey.Spacebar, Hex1bModifiers.None);
        });

    static Hex1bWidget Build(RootContext ctx, BoardStore store, DashState state)
    {
        RefreshLayoutSize(state);
        if (!state.SplashDone)
            return BuildSplash(ctx, store, state);
        var view = Replay.Build(store);
        var live = Replay.Live(view.Sessions);
        var sessions = Order(live, state.Stable);
        var overflow = Overflow(sessions);
        if (state.Stable)
        {
            if (state.SelectedOverflow >= overflow.Count)
                state.SelectedOverflow = overflow.Count - 1;
            if (state.SelectedOverflow >= 0 && overflow.Count == 0)
                state.SelectedOverflow = -1;
            if (state.SelectedSlot < 1 || state.SelectedSlot > BoardStore.SlotCount)
                state.SelectedSlot = 1;
            var occupied = state.SelectedOverflow >= 0
                ? overflow[state.SelectedOverflow]
                : sessions.Find(s => s.Slot == state.SelectedSlot);
            state.SelectedSessionId = occupied?.SessionId;
        }
        else if (sessions.Count == 0 && !state.Help)
        {
            return ctx.Border(v =>
            [
                v.Text("AGENT BOARD"),
                v.Text("No sessions yet."),
                v.Text("Connect a client: board setup grok"),
                v.Text("Or send a first report: board emit"),
                v.Text("? help   Q quit")
            ]).Title(" empty board ").InputBindings(b =>
            {
                BindLetter(b, Hex1bKey.Q, c => c.RequestStop(), "Quit");
                BindHelp(b, state);
            });
        }
        else
        {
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

            state.SelectedSessionId = sessions[state.Selected].SessionId;
            state.SelectedSlot = sessions[state.Selected].Slot;
        }

        var selected = state.Stable
            ? state.SelectedOverflow >= 0 && state.SelectedOverflow < overflow.Count
                ? overflow[state.SelectedOverflow]
                : sessions.Find(s => s.Slot == state.SelectedSlot)
            : sessions[state.Selected];

        if (state.Help)
            return BuildHelp(ctx, state);
        if (state.Picker && selected is not null)
            return BuildPicker(ctx, state, selected);
        if (state.Picker)
            state.Picker = false;

        var need = live.Count(s => Replay.Section(s) == "Needs You");
        var working = live.Count(s => Replay.PrimaryLabel(s) == "WORKING");
        var ready = live.Count(s => Replay.PrimaryLabel(s) == "READY");

        return ctx.VStack(v =>
        {
            var children = new List<Hex1bWidget>
            {
                HeaderBar(v, need, working, ready, state),
            };

            if (state.Details)
                children.Add(selected is null ? BuildEmptyDetails(v, state.SelectedSlot) : BuildDetails(v, selected));
            else if (state.Cards)
                children.Add(WithoutCardKeys(v, v.VScrollPanel(BuildCards(v, sessions, selected, state))).FillHeight());
            else
                children.Add(WithoutCardKeys(v, v.VScrollPanel(BuildList(v, sessions, selected, state))).FillHeight());

            children.Add(Footer(v, state));
            return children.ToArray();
        }).InputBindings(b => BindBoard(b, sessions, state, selected));
    }

    static Hex1bWidget BuildCards(WidgetContext<VStackWidget> ctx, List<SessionState> sessions, SessionState? selected, DashState state)
    {
        if (state.Stable)
        {
            var overflow = Overflow(sessions);
            return ctx.VStack(v =>
            {
                var children = new List<Hex1bWidget>
                {
                    v.WrapPanel(w => Enumerable.Range(1, BoardStore.SlotCount).Select(slot =>
                    {
                        var session = sessions.Find(s => s.Slot == slot);
                        var marked = state.SelectedOverflow < 0 && slot == state.SelectedSlot;
                        var card = session is null
                            ? EmptyCard(w, slot, marked)
                            : Card(w, session, marked);
                        var clickedSlot = slot;
                        var clicked = session;
                        return w.Padding(0, 1, 0, 1, Clickable(w, card, () => ClickSlot(sessions, state, clickedSlot, clicked)));
                    }).ToArray())
                };
                if (overflow.Count > 0)
                {
                    children.Add(v.Text("OVERFLOW"));
                    for (var i = 0; i < overflow.Count; i++)
                    {
                        var session = overflow[i];
                        var mark = i == state.SelectedOverflow ? "▸" : " ";
                        var label = Replay.PrimaryLabel(session);
                        var row = v.ThemePanel(
                            theme => theme.Set(GlobalTheme.ForegroundColor, StateColor(label)),
                            v.Text($"{mark} {label,-8} {session.Client ?? "-",-8} {Replay.DisplayName(session)}  {Replay.SummaryLine(session)}").Ellipsis());
                        var clicked = session;
                        children.Add(Clickable(v, row, () => ClickSession(sessions, state, clicked)));
                    }
                }

                return children.ToArray();
            });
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
                    children.Add(v.WrapPanel(w => cards.Select(s =>
                    {
                        var clicked = s;
                        return w.Padding(0, 1, 0, 1, Clickable(w, Card(w, s, s.SessionId == selected?.SessionId), () => ClickSession(sessions, state, clicked)));
                    }).ToArray()));
                    group.Clear();
                }

                section = next;
                group.Add(session);
            }

            if (section is not null)
            {
                children.Add(v.Text(section.ToUpperInvariant()));
                var cards = group.ToList();
                children.Add(v.WrapPanel(w => cards.Select(s =>
                {
                    var clicked = s;
                    return w.Padding(0, 1, 0, 1, Clickable(w, Card(w, s, s.SessionId == selected?.SessionId), () => ClickSession(sessions, state, clicked)));
                }).ToArray()));
            }

            return children.ToArray();
        });
    }

    static Hex1bWidget Card(WidgetContext<WrapPanelWidget> ctx, SessionState session, bool selected)
    {
        var label = Replay.PrimaryLabel(session);
        var color = StateColor(label);
        var title = CardTitle(session.Slot, label, selected);
        return ctx.ThemePanel(
            theme =>
            {
                var next = theme
                    .Set(GlobalTheme.ForegroundColor, color)
                    .Set(BorderTheme.BorderColor, selected ? Hex1bColor.White : color)
                    .Set(BorderTheme.TitleColor, selected ? Hex1bColor.White : color)
                    .Set(ProgressTheme.FilledForegroundColor, color)
                    .Set(SpinnerTheme.ForegroundColor, color);
                return NeedsYou(label) ? ApplyHeavyBorder(next) : next;
            },
            ctx.Border(card =>
            {
                var summary = Replay.SummaryLine(session);
                var summaryLine = string.Equals(summary, Replay.DisplayName(session), StringComparison.Ordinal)
                    ? ""
                    : summary;
                Hex1bWidget meter = label == "WORKING"
                    ? card.HStack(h => [h.Spinner(), h.Text(" working")])
                    : card.Text($"{StateMark(label)} {label.ToLowerInvariant()}");

                return
                [
                    card.Text(ClientAge(session)).Ellipsis(),
                    card.Text(Replay.DisplayName(session)).Ellipsis(),
                    card.Text(summaryLine).Ellipsis(),
                    meter
                ];
            }).Title(title).FixedWidth(34).FixedHeight(6)
        ).FixedWidth(34).FixedHeight(6);
    }

    static Hex1bWidget EmptyCard(WidgetContext<WrapPanelWidget> ctx, int slot, bool selected)
    {
        var color = selected ? Hex1bColor.White : Hex1bColor.DarkGray;
        var title = CardTitle(slot, "EMPTY", selected);
        return ctx.ThemePanel(
            theme => theme
                .Set(GlobalTheme.ForegroundColor, color)
                .Set(BorderTheme.BorderColor, color)
                .Set(BorderTheme.TitleColor, color),
            ctx.Border(card =>
            [
                card.Text(""),
                card.Center(card.Text("·")),
                card.Text(""),
                card.Text("")
            ]).Title(title).FixedWidth(34).FixedHeight(6)
        ).FixedWidth(34).FixedHeight(6);
    }

    static Hex1bWidget BuildList(WidgetContext<VStackWidget> ctx, List<SessionState> sessions, SessionState? selected, DashState state)
    {
        return ctx.VStack(v =>
        {
            var children = new List<Hex1bWidget>();
            if (state.Stable)
            {
                for (var slot = 1; slot <= BoardStore.SlotCount; slot++)
                {
                    var session = sessions.Find(s => s.Slot == slot);
                    var mark = state.SelectedOverflow < 0 && slot == state.SelectedSlot ? "▸" : " ";
                    var clickedSlot = slot;
                    var clicked = session;
                    if (session is null)
                    {
                        var empty = v.ThemePanel(
                            theme => theme.Set(GlobalTheme.ForegroundColor, Hex1bColor.DarkGray),
                            v.Text($"{mark} ○ [{slot}] EMPTY").Ellipsis());
                        children.Add(Clickable(v, empty, () => ClickSlot(sessions, state, clickedSlot, null)));
                        continue;
                    }

                    var label = Replay.PrimaryLabel(session);
                    var line = $"{mark} ● [{session.Slot}] {label,-8} {session.Client ?? "-",-8} {Replay.DisplayName(session)}  {Replay.SummaryLine(session)}  {Age(session)}";
                    var row = v.ThemePanel(
                        theme => theme.Set(GlobalTheme.ForegroundColor, StateColor(label)),
                        v.Text(line).Ellipsis());
                    children.Add(Clickable(v, row, () => ClickSlot(sessions, state, clickedSlot, clicked)));
                }

                var overflow = Overflow(sessions);
                if (overflow.Count > 0)
                {
                    children.Add(v.Text("OVERFLOW"));
                    for (var i = 0; i < overflow.Count; i++)
                    {
                        var session = overflow[i];
                        var mark = i == state.SelectedOverflow ? "▸" : " ";
                        var label = Replay.PrimaryLabel(session);
                        var row = v.ThemePanel(
                            theme => theme.Set(GlobalTheme.ForegroundColor, StateColor(label)),
                            v.Text($"{mark} ● [--] {label,-8} {session.Client ?? "-",-8} {Replay.DisplayName(session)}  {Replay.SummaryLine(session)}  {Age(session)}").Ellipsis());
                        var clicked = session;
                        children.Add(Clickable(v, row, () => ClickSession(sessions, state, clicked)));
                    }
                }

                return children.ToArray();
            }

            string? section = null;
            foreach (var session in sessions)
            {
                var next = Replay.Section(session);
                if (next != section)
                {
                    section = next;
                    children.Add(v.Text(section.ToUpperInvariant()));
                }

                var label = Replay.PrimaryLabel(session);
                var mark = session.SessionId == selected?.SessionId ? "▸" : " ";
                var line = $"{mark} ● [{session.Slot}] {label,-8} {session.Client ?? "-",-8} {Replay.DisplayName(session)}  {Replay.SummaryLine(session)}  {Age(session)}";
                var row = v.ThemePanel(
                    theme => theme.Set(GlobalTheme.ForegroundColor, StateColor(label)),
                    v.Text(line).Ellipsis());
                var clicked = session;
                children.Add(Clickable(v, row, () => ClickSession(sessions, state, clicked)));
            }

            return children.ToArray();
        });
    }

    static Hex1bWidget BuildEmptyDetails(WidgetContext<VStackWidget> ctx, int slot)
    {
        return ctx.Border(d =>
        [
            d.Text($"Slot {slot}  EMPTY"),
            d.Text("No session in this slot.")
        ]).Title(" details ");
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

        return WithoutCardKeys(ctx, ctx.Border(v =>
        {
            var lines = new List<Hex1bWidget>
            {
                v.Text(state.FocusOnConfirm
                    ? $"Choose a Ghostty pane for slot {selected.Slot}"
                    : $"Link slot {selected.Slot} to a Ghostty pane"),
                v.Text("Enter confirm   Esc cancel   U unlink   R refresh")
            };
            if (state.Panes.Count == 0)
                lines.Add(v.Text("No Ghostty panes found. Switch manually."));
            for (var i = 0; i < state.Panes.Count; i++)
            {
                var pane = state.Panes[i];
                var mark = i == state.PaneIndex ? "▸" : " ";
                var index = i;
                lines.Add(Clickable(v, v.Text($"{mark} {pane.Device}  {pane.Title}  pid {pane.Pid}").Ellipsis(), () => state.PaneIndex = index));
            }

            return lines.ToArray();
        }).Title(" panes ").InputBindings(b =>
        {
            b.Key(Hex1bKey.Escape).Global().Action(() => state.Picker = false, "Cancel");
            b.Key(Hex1bKey.DownArrow).Global().Action(() => state.PaneIndex++, "Next");
            b.Key(Hex1bKey.UpArrow).Global().Action(() => state.PaneIndex--, "Prev");
            BindLetter(b, Hex1bKey.R, () => state.Panes = Navigation.Discover(), "Refresh");
            BindLetter(b, Hex1bKey.U, () => Navigation.Unlink(selected.SessionId), "Unlink");
            b.Key(Hex1bKey.Enter).Global().Action(() =>
            {
                if (state.PaneIndex < 0 || state.PaneIndex >= state.Panes.Count)
                    return;
                var pane = state.Panes[state.PaneIndex];
                if (!Navigation.Link(selected.SessionId, pane))
                    return;
                if (state.FocusOnConfirm && pane.TerminalId is { } id)
                    Navigation.FocusGhostty(id);
                state.Picker = false;
            }, "Confirm");
        }));
    }

    static void BindBoard(InputBindingsBuilder b, List<SessionState> sessions, DashState state, SessionState? selected)
    {
        BindLetter(b, Hex1bKey.Q, c => c.RequestStop(), "Quit");
        b.Key(Hex1bKey.RightArrow).Global().Action(() => MoveSelection(sessions, state, 1), "Next");
        b.Key(Hex1bKey.DownArrow).Global().Action(() => MoveSelection(sessions, state, 1, vertical: true), "Next");
        b.Key(Hex1bKey.LeftArrow).Global().Action(() => MoveSelection(sessions, state, -1), "Prev");
        b.Key(Hex1bKey.UpArrow).Global().Action(() => MoveSelection(sessions, state, -1, vertical: true), "Prev");
        for (var digit = 1; digit <= 9; digit++)
        {
            var chosen = digit;
            b.Key(DigitKey(chosen)).Global().Action(() => OnDigit(sessions, state, chosen), "Slot");
        }
        b.Key(Hex1bKey.D0).Global().Action(() => OnDigit(sessions, state, 10), "Slot");
        b.Key(Hex1bKey.OemMinus).Global().Action(() => OnDigit(sessions, state, 11), "Slot");
        b.Key(Hex1bKey.OemPlus).Global().Action(() => OnDigit(sessions, state, 12), "Slot");
        b.Key(Hex1bKey.Enter).Global().Action(() => state.Details = !state.Details, "Details");
        b.Key(Hex1bKey.Escape).Global().Action(() =>
        {
            if (state.Moving)
                state.Moving = false;
            else if (state.Help)
                state.Help = false;
            else
                state.Details = false;
        }, "Back");
        BindLetter(b, Hex1bKey.V, () => state.Cards = !state.Cards, "View");
        BindLetter(b, Hex1bKey.M, () => state.Stable = !state.Stable, "Mode");
        BindLetter(b, Hex1bKey.J, () => JumpSelected(state, selected), "Jump");
        b.Key(Hex1bKey.Spacebar).Global().Action(() => JumpSelected(state, selected), "Jump");
        BindLetter(b, Hex1bKey.D, () => new BoardStore().Defrag(), "Defrag");
        BindLetter(b, Hex1bKey.P, () =>
        {
            if (!string.IsNullOrWhiteSpace(state.SelectedSessionId))
                state.Moving = true;
        }, "Place");
        BindLetter(b, Hex1bKey.L, () =>
        {
            if (selected is not null)
                OpenPicker(state, focus: false);
        }, "Link");
        BindHelp(b, state);
    }

    static Hex1bWidget HeaderBar(WidgetContext<VStackWidget> ctx, int need, int working, int ready, DashState state) =>
        ctx.InfoBar(bar =>
        [
            bar.Section(" AGENT BOARD", Hex1bColor.Black, Hex1bColor.Cyan),
            bar.Divider("  "),
            bar.Section($"{need} need you", Hex1bColor.Black, need > 0 ? Hex1bColor.Yellow : Hex1bColor.Gray),
            bar.Divider("  "),
            bar.Section($"{working} working", Hex1bColor.Black, Hex1bColor.Cyan),
            bar.Divider("  "),
            bar.Section($"{ready} ready", Hex1bColor.Black, Hex1bColor.Green),
            bar.Divider("  "),
            bar.Section($"{(state.Cards ? "cards" : "list")} · {(state.Stable ? "stable" : "missions")}")
        ]);

    static Hex1bWidget HelpHeader(WidgetContext<VStackWidget> ctx) =>
        ctx.InfoBar(bar =>
        [
            bar.Section(" AGENT BOARD", Hex1bColor.Black, Hex1bColor.Cyan),
            bar.Divider("  "),
            bar.Section("help")
        ]);

    static Hex1bWidget BuildSplash(RootContext ctx, BoardStore store, DashState state)
    {
        if (state.SplashStartedAt == default)
            state.SplashStartedAt = DateTimeOffset.UtcNow;

        var elapsed = DateTimeOffset.UtcNow - state.SplashStartedAt;
        var ms = elapsed.TotalMilliseconds;
        var agents = Order(Replay.Live(Replay.Build(store).Sessions), state.Stable);
        var title = Typed("AGENT BOARD", ms, startMs: 700, stepMs: 70);
        const double revealStart = 3100;
        const double revealEvery = 350;
        const double slotStep = 250;
        var rosterFinishedAt = revealStart + agents.Count * revealEvery;
        var handoffDuration = Math.Max(1200, agents.Count * slotStep + 500);
        var handoffAt = Math.Max(7000, rosterFinishedAt + 500 + handoffDuration);
        var handoffStart = handoffAt - handoffDuration;
        if (ms >= handoffAt)
            state.SplashDone = true;

        if (ms >= handoffStart)
            return BuildSplashHandoff(ctx, store, state, ms, handoffStart, handoffAt, slotStep, agents);

        var splash = ctx.ThemePanel(
            theme => theme
                .Set(GlobalTheme.ForegroundColor, Hex1bColor.White)
                .Set(GlobalTheme.BackgroundColor, Hex1bColor.Black),
            ctx.VStack(v =>
            {
                var children = new List<Hex1bWidget>
                {
                    v.Text(""),
                    HelpLogo(v, state),
                    v.Text(""),
                    v.Center(v.Text("PRESS ANY KEY TO SKIP"))
                };

                if (ms >= 700)
                {
                    children.Add(v.ThemePanel(
                        theme => theme.Set(GlobalTheme.ForegroundColor, Hex1bColor.Cyan),
                        v.Center(v.Text(title))));
                }

                if (ms >= 1400)
                {
                    children.Add(v.Text(""));
                    children.Add(v.ThemePanel(
                        theme => theme.Set(GlobalTheme.ForegroundColor, Hex1bColor.Green),
                        v.Text("  SELF TEST")));
                    if (ms >= 1750)
                        children.Add(v.ThemePanel(theme => theme.Set(GlobalTheme.ForegroundColor, Hex1bColor.Green), v.Text("  MEMORY ...... OK")));
                    if (ms >= 2050)
                        children.Add(v.ThemePanel(theme => theme.Set(GlobalTheme.ForegroundColor, Hex1bColor.Green), v.Text("  HOOKS ....... OK")));
                    if (ms >= 2350)
                        children.Add(v.ThemePanel(theme => theme.Set(GlobalTheme.ForegroundColor, Hex1bColor.Green), v.Text("  STORE ....... OK")));
                }

                if (ms >= 2700)
                {
                    children.Add(v.Text(""));
                    if (agents.Count == 0)
                    {
                        children.Add(v.ThemePanel(
                            theme => theme.Set(GlobalTheme.ForegroundColor, Hex1bColor.Yellow),
                            v.Text("  NO AGENTS FOUND")));
                        children.Add(v.Text("  Connect a client: board setup grok"));
                    }
                    else
                    {
                        children.Add(v.ThemePanel(
                            theme => theme.Set(GlobalTheme.ForegroundColor, Hex1bColor.Yellow),
                            v.Text($"  FOUND {agents.Count} AGENTS")));
                        var shown = Math.Min(agents.Count, Math.Max(0, (int)((ms - revealStart) / revealEvery) + 1));
                        if (ms < revealStart)
                            shown = 0;
                        for (var i = 0; i < shown; i++)
                        {
                            var session = agents[i];
                            var label = Replay.PrimaryLabel(session);
                            var slot = session.Slot is >= 1 and <= BoardStore.SlotCount ? session.Slot.ToString() : "-";
                            var line = $"  [{slot}] {Replay.DisplayName(session)}";
                            var details = $"      {session.Client ?? "-"} · {label}";
                            children.Add(v.ThemePanel(
                                theme => theme.Set(GlobalTheme.ForegroundColor, StateColor(label)),
                                v.VStack(row => [row.Text(line).Wrap(), row.Text(details).Wrap()])));
                        }
                    }
                }

                children.Add(v.Text(""));

                return children.ToArray();
            }));

        return splash.RedrawAfter(80).InputBindings(b => BindSplash(b, state));
    }

    static Hex1bWidget BuildSplashHandoff(RootContext ctx, BoardStore store, DashState state, double ms, double handoffStart, double handoffAt, double slotStep, List<SessionState> agents)
    {
        var live = Replay.Live(Replay.Build(store).Sessions);
        var sessions = Order(live, state.Stable);
        var overflow = Overflow(sessions);
        SessionState? selected;
        if (state.Stable)
        {
            if (state.SelectedOverflow >= overflow.Count)
                state.SelectedOverflow = overflow.Count - 1;
            if (state.SelectedOverflow >= 0 && overflow.Count == 0)
                state.SelectedOverflow = -1;
            if (state.SelectedSlot < 1 || state.SelectedSlot > BoardStore.SlotCount)
                state.SelectedSlot = 1;
            selected = state.SelectedOverflow >= 0
                ? overflow[state.SelectedOverflow]
                : sessions.Find(s => s.Slot == state.SelectedSlot);
            state.SelectedSessionId = selected?.SessionId;
        }
        else if (sessions.Count == 0 && !state.Help)
        {
            return ctx.Border(v =>
            [
                v.Text("AGENT BOARD"),
                v.Text("No sessions yet."),
                v.Text("Connect a client: board setup grok"),
                v.Text("Or send a first report: board emit"),
                v.Text("? help   Q quit")
            ]).Title(" empty board ").InputBindings(b => BindSplash(b, state));
        }
        else
        {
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
            selected = sessions[state.Selected];
            state.SelectedSessionId = selected.SessionId;
            state.SelectedSlot = selected.Slot;
        }
        var revealCount = Math.Min(agents.Count, Math.Max(0, (int)((ms - handoffStart) / slotStep) + 1));
        var revealed = sessions.Take(revealCount).ToList();
        if (ms >= handoffAt)
            revealed = sessions;

        return ctx.VStack(v =>
        {
            var children = new List<Hex1bWidget>
            {
                HeaderBar(v, live.Count(s => Replay.Section(s) == "Needs You"),
                    live.Count(s => Replay.PrimaryLabel(s) == "WORKING"),
                    live.Count(s => Replay.PrimaryLabel(s) == "READY"), state)
            };

            if (state.Details)
                children.Add(selected is null ? BuildEmptyDetails(v, state.SelectedSlot) : BuildDetails(v, selected));
            else if (state.Cards)
                children.Add(WithoutCardKeys(v, v.VScrollPanel(BuildCards(v, revealed, selected, state))).FillHeight());
            else
                children.Add(WithoutCardKeys(v, v.VScrollPanel(BuildList(v, revealed, selected, state))).FillHeight());

            children.Add(Footer(v, state));
            return children.ToArray();
        }).InputBindings(b => BindSplash(b, state));
    }

    static string Typed(string text, double ms, int startMs, int stepMs)
    {
        if (ms < startMs)
            return "";
        var count = Math.Min(text.Length, (int)((ms - startMs) / stepMs) + 1);
        return text[..count];
    }

    static void BindSplash(InputBindingsBuilder b, DashState state)
    {
        void Start() => state.SplashDone = true;
        b.AnyCharacter().Action(_ => Start(), "Start");
        b.Key(Hex1bKey.Enter).Global().Action(Start, "Start");
        b.Key(Hex1bKey.Spacebar).Global().Action(Start, "Start");
        b.Key(Hex1bKey.Escape).Global().Action(Start, "Start");
        b.Key(Hex1bKey.UpArrow).Global().Action(Start, "Start");
        b.Key(Hex1bKey.DownArrow).Global().Action(Start, "Start");
        b.Key(Hex1bKey.LeftArrow).Global().Action(Start, "Start");
        b.Key(Hex1bKey.RightArrow).Global().Action(Start, "Start");
        BindLetter(b, Hex1bKey.Q, Start, "Start");
    }

    static void BindHelp(InputBindingsBuilder b, DashState state)
    {
        b.Key(Hex1bKey.OemQuestion).Global().Action(() => state.Help = !state.Help, "Help");
        b.Shift().Key(Hex1bKey.OemQuestion).Global().Action(() => state.Help = !state.Help, "Help");
        b.Key(Hex1bKey.F1).Global().Action(() => state.Help = !state.Help, "Help");
    }

    static Hex1bWidget BuildHelp(RootContext ctx, DashState state)
    {
        return ctx.VStack(v =>
        [
            HelpHeader(v),
            HelpLogo(v, state),
            v.Text("Watch Grok, Claude, and Codex from one terminal."),
            v.Text("Board never types into an agent pane."),
            v.Text(""),
            v.Text("States"),
            v.Text("  ! BLOCKED, QUESTION, APPROVAL, FAILED"),
            v.Text("  ● WORKING"),
            v.Text("  ✓ READY for five minutes, then IDLE"),
            v.Text("  · EMPTY"),
            v.Text(""),
            v.Text("Slots"),
            v.Text("  A live session keeps its slot. An ended session frees it."),
            v.Text("  Select with 1-9, 0 for 10, - for 11, and = for 12."),
            v.Text("  A thirteenth live session waits in OVERFLOW."),
            v.Text(""),
            v.Text("Keys"),
            v.Text("  Arrows and slot keys select. Enter opens Details."),
            v.Text("  Click, J, or Space jumps. L links a Ghostty pane and leaves focus here."),
            v.Text("  P places or swaps. D defrags. V cards/list. M stable/missions."),
            v.Text("  ? help. Esc closes help or Details. Q quit."),
            v.Text(""),
            v.Text("© 2026 Kaizenio, Inc."),
            v.Text("Esc close   Q quit")
        ]).InputBindings(b =>
        {
            BindLetter(b, Hex1bKey.Q, c => c.RequestStop(), "Quit");
            BindHelp(b, state);
            b.Key(Hex1bKey.Escape).Global().Action(() => state.Help = false, "Close");
        });
    }

    static Hex1bWidget HelpLogo<TParent>(WidgetContext<TParent> ctx, DashState state)
        where TParent : Hex1bWidget
    {
        try
        {
            var wide = state.LayoutWidth >= 50;
            var logo = wide ? KaizenLogo.Wordmark.Value : KaizenLogo.Monogram.Value;
            var width = wide ? 42 : 8;
            var height = wide ? 4 : 4;
            return ctx.KgpImage(
                logo.Rgba,
                logo.Width,
                logo.Height,
                fallback => fallback.VStack(f => wide
                    ?
                    [
                        f.Text("  ▄▄▄▄"),
                        f.Text("  █ ▀█   KAIZEN.IO"),
                        f.Text("  █▄•█"),
                        f.Text("")
                    ]
                    :
                    [
                        f.Text("▄▄▄▄"),
                        f.Text("█ ▀█"),
                        f.Text("█▄•█"),
                        f.Text("")
                    ]),
                width,
                height).Fit();
        }
        catch (Exception)
        {
            return ctx.Text("K·  KAIZEN.IO");
        }
    }

    static Hex1bWidget Clickable<TParent>(WidgetContext<TParent> ctx, Hex1bWidget child, Action click)
        where TParent : Hex1bWidget
        => ctx.Interactable(_ => child).OnClick(_ => click());

    static void ClickSlot(List<SessionState> sessions, DashState state, int slot, SessionState? session)
    {
        if (state.Moving)
        {
            PlaceSelected(sessions, state, slot);
            state.Moving = false;
            return;
        }

        SelectSlot(sessions, state, slot);
        if (session is not null)
            JumpSelected(state, session);
    }

    static void ClickSession(List<SessionState> sessions, DashState state, SessionState session)
    {
        if (session.Slot is >= 1 and <= BoardStore.SlotCount)
        {
            ClickSlot(sessions, state, session.Slot, session);
            return;
        }

        var overflow = Overflow(sessions);
        var index = overflow.FindIndex(s => s.SessionId == session.SessionId);
        if (index >= 0)
        {
            state.SelectedOverflow = index;
            state.SelectedSessionId = session.SessionId;
        }

        JumpSelected(state, session);
    }

    static void JumpSelected(DashState state, SessionState? selected)
    {
        if (selected is null)
            return;
        if (Navigation.TryJump(selected) != JumpOutcome.Focused)
            OpenPicker(state, focus: true);
    }

    static void OpenPicker(DashState state, bool focus)
    {
        state.Panes = Navigation.Discover();
        state.Picker = true;
        state.FocusOnConfirm = focus;
        state.PaneIndex = 0;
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

    static Hex1bKey DigitKey(int digit) => digit switch
    {
        0 => Hex1bKey.D0,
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

    static readonly Hex1bColor BrandOrange = Hex1bColor.FromRgb(249, 54, 16);

    static Hex1bWidget Footer(WidgetContext<VStackWidget> ctx, DashState state) =>
        ctx.VStack(v => HintLines(state).Select(line => (Hex1bWidget)v.Text(line)).ToArray());

    static string[] HintLines(DashState state)
    {
        var width = Math.Max(1, state.LayoutWidth > 0 ? state.LayoutWidth : 110);
        return StretchHint(HintItems(state), width);
    }

    static string[] HintItems(DashState state) =>
        state.Moving
            ? ["place in slot", "[1-9]", "[0]", "[-]", "[=]", "[Esc] cancel"]
            : ["[↑↓←→][1-9 0-=] select", "[J] jump", "[↵] open", "[V] view", "[M] mode", "[P] place", "[D] defrag", "[L] link", "[?] help", "[Q] quit"];

    static string[] StretchHint(string[] items, int width)
    {
        var lines = new List<List<string>>();
        var current = new List<string>();
        var used = 0;
        foreach (var item in items)
        {
            var next = current.Count == 0 ? item.Length : used + 1 + item.Length;
            if (current.Count > 0 && next > width)
            {
                lines.Add(current);
                current = [item];
                used = item.Length;
                continue;
            }

            current.Add(item);
            used = next;
        }

        if (current.Count > 0)
            lines.Add(current);

        return lines.Select(line => StretchLine(line, width)).ToArray();
    }

    static string StretchLine(List<string> items, int width)
    {
        if (items.Count == 1)
            return items[0];

        var used = items.Sum(item => item.Length);
        var gaps = items.Count - 1;
        var extra = Math.Max(gaps, width - used);
        var gap = extra / gaps;
        var rem = extra % gaps;
        var line = new System.Text.StringBuilder();
        for (var i = 0; i < items.Count; i++)
        {
            if (i > 0)
                line.Append(' ', gap + (i <= rem ? 1 : 0));
            line.Append(items[i]);
        }

        return line.ToString();
    }

    static string CardTitle(int slot, string label, bool selected) =>
        $" {(selected ? "▸" : " ")} {SlotTitle(slot)}  {StateMark(label)} {label} ";

    static string SlotTitle(int slot) => slot switch
    {
        10 => "10 [0]",
        11 => "11 [-]",
        12 => "12 [=]",
        _ => slot.ToString()
    };

    static string StateMark(string label) => label switch
    {
        "BLOCKED" or "QUESTION" or "APPROVAL" or "FAILED" => "!",
        "WORKING" => "●",
        "READY" => "✓",
        "EMPTY" => "·",
        _ => "·"
    };

    static bool NeedsYou(string label) =>
        label is "BLOCKED" or "QUESTION" or "APPROVAL" or "FAILED";

    static Hex1bTheme ApplyHeavyBorder(Hex1bTheme theme) =>
        theme
            .Set(BorderTheme.TopLeftCorner, "╔")
            .Set(BorderTheme.TopRightCorner, "╗")
            .Set(BorderTheme.BottomLeftCorner, "╚")
            .Set(BorderTheme.BottomRightCorner, "╝")
            .Set(BorderTheme.HorizontalLine, "═")
            .Set(BorderTheme.VerticalLine, "║")
            .Set(BorderTheme.TopLine, "═")
            .Set(BorderTheme.BottomLine, "═")
            .Set(BorderTheme.LeftLine, "║")
            .Set(BorderTheme.RightLine, "║");

    static string ClientAge(SessionState session)
    {
        var client = session.Client ?? "agent";
        var age = Age(session);
        var width = 30;
        var gap = Math.Max(1, width - client.Length - age.Length);
        return client + new string(' ', gap) + age;
    }

    static List<SessionState> Overflow(List<SessionState> sessions) =>
        sessions.Where(s => s.Slot is < 1 or > BoardStore.SlotCount).OrderBy(Replay.DisplayName).ThenBy(s => s.SessionId).ToList();

    static void MoveSelection(List<SessionState> sessions, DashState state, int delta, bool vertical = false)
    {
        state.SlotDigits = "";
        if (state.Stable)
        {
            MoveStableSelection(sessions, state, delta, vertical);
            return;
        }

        SelectIndex(sessions, state, state.Selected + delta);
    }

    static void MoveStableSelection(List<SessionState> sessions, DashState state, int delta, bool vertical)
    {
        var overflow = Overflow(sessions);
        if (state.SelectedOverflow >= 0)
        {
            var next = state.SelectedOverflow + delta;
            if (next < 0)
            {
                state.SelectedOverflow = -1;
                SelectSlot(sessions, state, BoardStore.SlotCount);
                return;
            }

            state.SelectedOverflow = Math.Min(next, Math.Max(overflow.Count - 1, 0));
            if (overflow.Count > 0)
                state.SelectedSessionId = overflow[state.SelectedOverflow].SessionId;
            return;
        }

        var step = vertical && state.Cards ? CardColumns(state) * delta : delta;
        var slot = state.SelectedSlot + step;
        if (vertical && state.Cards && delta < 0 && slot < 1)
            return;
        if (slot > BoardStore.SlotCount)
        {
            if (overflow.Count > 0)
            {
                state.SelectedOverflow = 0;
                state.SelectedSessionId = overflow[0].SessionId;
            }
            return;
        }

        SelectSlot(sessions, state, slot);
    }

    static void RefreshLayoutSize(DashState state)
    {
        if (state.FixedLayoutSize)
            return;
        try
        {
            state.LayoutWidth = Console.WindowWidth;
            state.LayoutHeight = Console.WindowHeight;
        }
        catch (IOException)
        {
        }
    }

    static int CardColumns(DashState state)
    {
        var width = state.LayoutWidth > 0 ? state.LayoutWidth : 110;
        var height = state.LayoutHeight > 0 ? state.LayoutHeight : 36;
        var columns = ColumnsForWidth(width);
        var rows = (BoardStore.SlotCount + columns - 1) / columns;
        if (2 + HintLines(state).Length + rows * 7 > height)
            columns = ColumnsForWidth(width - 1);
        return columns;
    }

    static int ColumnsForWidth(int width)
    {
        var columns = 1;
        while ((columns + 1) * 35 <= width)
            columns++;
        return columns;
    }

    static void OnDigit(List<SessionState> sessions, DashState state, int slot)
    {
        if (state.Moving || state.SelectedOverflow >= 0)
        {
            PlaceSelected(sessions, state, slot);
            state.Moving = false;
            return;
        }

        SelectSlot(sessions, state, slot);
    }

    static void PlaceSelected(List<SessionState> sessions, DashState state, int slot)
    {
        if (string.IsNullOrWhiteSpace(state.SelectedSessionId))
            return;
        new BoardStore().MoveSession(state.SelectedSessionId, slot);
        state.SelectedOverflow = -1;
        SelectSlot(sessions, state, slot);
    }

    static void SelectSlot(List<SessionState> sessions, DashState state, int slot)
    {
        if (slot < 1)
            slot = 1;
        if (slot > BoardStore.SlotCount)
            slot = BoardStore.SlotCount;
        state.SelectedSlot = slot;
        state.SelectedOverflow = -1;
        var session = sessions.Find(s => s.Slot == slot);
        state.SelectedSessionId = session?.SessionId;
        if (session is not null)
            state.Selected = sessions.FindIndex(s => s.SessionId == session.SessionId);
    }

    static void TypeSlotDigit(List<SessionState> sessions, DashState state, int digit)
    {
        if (state.SlotDigits.Length >= 4)
            state.SlotDigits = "";
        state.SlotDigits += digit.ToString();
        state.SlotDigitsAt = DateTimeOffset.UtcNow;
        CommitTypedSlot(sessions, state, force: false);
        if (!string.IsNullOrEmpty(state.SlotDigits))
        {
            var invalidate = state.Invalidate;
            _ = Task.Run(async () =>
            {
                await Task.Delay(700);
                invalidate?.Invoke();
            });
        }
    }

    static bool SlotDigitsExpired(DashState state) =>
        !string.IsNullOrEmpty(state.SlotDigits)
        && DateTimeOffset.UtcNow - state.SlotDigitsAt >= TimeSpan.FromMilliseconds(700);

    static void CommitTypedSlot(List<SessionState> sessions, DashState state, bool force)
    {
        if (string.IsNullOrEmpty(state.SlotDigits))
            return;
        if (!int.TryParse(state.SlotDigits, out var slot))
        {
            state.SlotDigits = "";
            return;
        }

        var prefix = state.SlotDigits;
        var matches = sessions.Count(s => s.Slot.ToString().StartsWith(prefix, StringComparison.Ordinal));
        var exact = sessions.FindIndex(s => s.Slot == slot);
        if (exact >= 0 && (force || matches == 1))
        {
            SelectIndex(sessions, state, exact);
            state.SlotDigits = "";
            return;
        }

        if (force || matches == 0)
            state.SlotDigits = "";
    }

    static void SelectIndex(List<SessionState> sessions, DashState state, int index)
    {
        if (sessions.Count == 0)
            return;
        if (index < 0)
            index = 0;
        if (index >= sessions.Count)
            index = sessions.Count - 1;
        state.Selected = index;
        state.SelectedSessionId = sessions[index].SessionId;
    }

    static void BindLetter(InputBindingsBuilder b, Hex1bKey key, Action action, string description)
    {
        b.Key(key).Global().Action(action, description);
        b.Shift().Key(key).Global().Action(action, description);
    }

    static void BindLetter(InputBindingsBuilder b, Hex1bKey key, Action<InputBindingActionContext> action, string description)
    {
        b.Key(key).Global().Action(action, description);
        b.Shift().Key(key).Global().Action(action, description);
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
        public bool Help;
        public bool SplashDone = true;
        public DateTimeOffset SplashStartedAt;
        public bool Picker;
        public bool FocusOnConfirm;
        public int Selected;
        public int SelectedSlot = 1;
        public int SelectedOverflow = -1;
        public bool Moving;
        public int PaneIndex;
        public string? SelectedSessionId;
        public string SlotDigits = "";
        public DateTimeOffset SlotDigitsAt;
        public Action? Invalidate;
        public int LayoutWidth = 110;
        public int LayoutHeight = 36;
        public bool FixedLayoutSize;
        public List<DetectedPane> Panes = [];
    }
}
