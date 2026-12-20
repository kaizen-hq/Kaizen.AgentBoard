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
                    state.Invalidate = () => captured.Invalidate();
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
        var overflow = Overflow(sessions);
        if (state.Stable)
        {
            if (state.SelectedOverflow >= overflow.Count)
                state.SelectedOverflow = overflow.Count - 1;
            if (state.SelectedOverflow >= 0 && overflow.Count == 0)
                state.SelectedOverflow = -1;
            if (state.SelectedSlot < 1 || state.SelectedSlot > 9)
                state.SelectedSlot = 1;
            var occupied = state.SelectedOverflow >= 0
                ? overflow[state.SelectedOverflow]
                : sessions.Find(s => s.Slot == state.SelectedSlot);
            state.SelectedSessionId = occupied?.SessionId;
        }
        else if (sessions.Count == 0)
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
                BindLetter(b, Hex1bKey.Q, c => c.RequestStop(), "Quit");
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
                v.Text(Hint(state)).Ellipsis()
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
                children.Add(selected is null ? BuildEmptyDetails(v, state.SelectedSlot) : BuildDetails(v, selected));
            else if (state.Cards)
                children.Add(v.VScrollPanel(BuildCards(v, sessions, selected, state.Stable, state.SelectedSlot, state.SelectedOverflow)));
            else
                children.Add(v.VScrollPanel(BuildList(v, sessions, selected, state.Stable, state.SelectedSlot, state.SelectedOverflow)));

            return children.ToArray();
        }).InputBindings(b => BindBoard(b, sessions, state, selected));
    }

    static Hex1bWidget BuildCards(WidgetContext<VStackWidget> ctx, List<SessionState> sessions, SessionState? selected, bool stable, int selectedSlot, int selectedOverflow)
    {
        if (stable)
        {
            var overflow = Overflow(sessions);
            return ctx.VStack(v =>
            {
                var children = new List<Hex1bWidget>
                {
                    v.WrapPanel(w => Enumerable.Range(1, 9).Select(slot =>
                    {
                        var session = sessions.Find(s => s.Slot == slot);
                        var marked = selectedOverflow < 0 && slot == selectedSlot;
                        return session is null
                            ? EmptyCard(w, slot, marked)
                            : Card(w, session, marked);
                    }).ToArray())
                };
                if (overflow.Count > 0)
                {
                    children.Add(v.Text("OVERFLOW"));
                    for (var i = 0; i < overflow.Count; i++)
                    {
                        var session = overflow[i];
                        var mark = i == selectedOverflow ? ">" : " ";
                        var label = Replay.PrimaryLabel(session);
                        children.Add(v.ThemePanel(
                            theme => theme.Set(GlobalTheme.ForegroundColor, StateColor(label)),
                            v.Text($"{mark} {label,-8} {session.Client ?? "-",-8} {Replay.DisplayName(session)}  {Replay.SummaryLine(session)}").Ellipsis()));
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
                    children.Add(v.WrapPanel(w => cards.Select(s => Card(w, s, s.SessionId == selected?.SessionId)).ToArray()));
                    group.Clear();
                }

                section = next;
                group.Add(session);
            }

            if (section is not null)
            {
                children.Add(v.Text(section.ToUpperInvariant()));
                var cards = group.ToList();
                children.Add(v.WrapPanel(w => cards.Select(s => Card(w, s, s.SessionId == selected?.SessionId)).ToArray()));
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

    static Hex1bWidget EmptyCard(WidgetContext<WrapPanelWidget> ctx, int slot, bool selected)
    {
        var color = Hex1bColor.DarkGray;
        var title = $"{(selected ? "> " : "")}{slot}  EMPTY";
        return ctx.ThemePanel(
            theme => theme
                .Set(GlobalTheme.ForegroundColor, color)
                .Set(BorderTheme.BorderColor, selected ? Hex1bColor.White : color)
                .Set(BorderTheme.TitleColor, selected ? Hex1bColor.White : color),
            ctx.Border(card =>
            [
                card.Text(""),
                card.Text("empty"),
                card.Text(""),
                card.Text("")
            ]).Title(title).FixedWidth(34).FixedHeight(6)
        ).FixedWidth(34).FixedHeight(6);
    }

    static Hex1bWidget BuildList(WidgetContext<VStackWidget> ctx, List<SessionState> sessions, SessionState? selected, bool stable, int selectedSlot, int selectedOverflow)
    {
        return ctx.VStack(v =>
        {
            var children = new List<Hex1bWidget>();
            if (stable)
            {
                for (var slot = 1; slot <= 9; slot++)
                {
                    var session = sessions.Find(s => s.Slot == slot);
                    var mark = selectedOverflow < 0 && slot == selectedSlot ? ">" : " ";
                    if (session is null)
                    {
                        children.Add(v.ThemePanel(
                            theme => theme.Set(GlobalTheme.ForegroundColor, Hex1bColor.DarkGray),
                            v.Text($"{mark} ○ [{slot}] EMPTY").Ellipsis()));
                        continue;
                    }

                    var label = Replay.PrimaryLabel(session);
                    var line = $"{mark} ● [{session.Slot}] {label,-8} {session.Client ?? "-",-8} {Replay.DisplayName(session)}  {Replay.SummaryLine(session)}  {Age(session)}";
                    children.Add(v.ThemePanel(
                        theme => theme.Set(GlobalTheme.ForegroundColor, StateColor(label)),
                        v.Text(line).Ellipsis()));
                }

                var overflow = Overflow(sessions);
                if (overflow.Count > 0)
                {
                    children.Add(v.Text("OVERFLOW"));
                    for (var i = 0; i < overflow.Count; i++)
                    {
                        var session = overflow[i];
                        var mark = i == selectedOverflow ? ">" : " ";
                        var label = Replay.PrimaryLabel(session);
                        children.Add(v.ThemePanel(
                            theme => theme.Set(GlobalTheme.ForegroundColor, StateColor(label)),
                            v.Text($"{mark} ● [--] {label,-8} {session.Client ?? "-",-8} {Replay.DisplayName(session)}  {Replay.SummaryLine(session)}  {Age(session)}").Ellipsis()));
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
                var mark = session.SessionId == selected?.SessionId ? ">" : " ";
                var line = $"{mark} ● [{session.Slot}] {label,-8} {session.Client ?? "-",-8} {Replay.DisplayName(session)}  {Replay.SummaryLine(session)}  {Age(session)}";
                children.Add(v.ThemePanel(
                    theme => theme.Set(GlobalTheme.ForegroundColor, StateColor(label)),
                    v.Text(line).Ellipsis()));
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
            BindLetter(b, Hex1bKey.R, () => state.Panes = Navigation.Discover(), "Refresh");
            BindLetter(b, Hex1bKey.U, () => Navigation.Unlink(selected.SessionId), "Unlink");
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

    static void BindBoard(InputBindingsBuilder b, List<SessionState> sessions, DashState state, SessionState? selected)
    {
        BindLetter(b, Hex1bKey.Q, c => c.RequestStop(), "Quit");
        b.Key(Hex1bKey.RightArrow).Global().Action(() => MoveSelection(sessions, state, 1), "Next");
        b.Key(Hex1bKey.DownArrow).Global().Action(() => MoveSelection(sessions, state, 1), "Next");
        b.Key(Hex1bKey.LeftArrow).Global().Action(() => MoveSelection(sessions, state, -1), "Prev");
        b.Key(Hex1bKey.UpArrow).Global().Action(() => MoveSelection(sessions, state, -1), "Prev");
        for (var digit = 1; digit <= 9; digit++)
        {
            var chosen = digit;
            b.Key(DigitKey(chosen)).Global().Action(() => OnDigit(sessions, state, chosen), "Slot");
        }
        b.Key(Hex1bKey.Enter).Action(() => state.Details = !state.Details, "Details");
        b.Key(Hex1bKey.Escape).Action(() =>
        {
            if (state.Moving)
                state.Moving = false;
            else
                state.Details = false;
        }, "Back");
        BindLetter(b, Hex1bKey.V, () => state.Cards = !state.Cards, "View");
        BindLetter(b, Hex1bKey.M, () => state.Stable = !state.Stable, "Mode");
        BindLetter(b, Hex1bKey.J, () => JumpSelected(selected), "Jump");
        b.Key(Hex1bKey.Spacebar).Action(() => JumpSelected(selected), "Jump");
        BindLetter(b, Hex1bKey.D, () => new BoardStore().Defrag(), "Defrag");
        BindLetter(b, Hex1bKey.P, () =>
        {
            if (!string.IsNullOrWhiteSpace(state.SelectedSessionId))
                state.Moving = true;
        }, "Place");
        BindLetter(b, Hex1bKey.L, () =>
        {
            if (selected is not null)
                OpenPicker(state, link: true);
        }, "Link");
    }

    static void JumpSelected(SessionState? selected)
    {
        if (selected is not null)
            Navigation.JumpSession(selected);
    }

    static void OpenPicker(DashState state, bool link)
    {
        state.Panes = Navigation.Discover();
        state.Picker = true;
        state.LinkOnConfirm = link;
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

    static string Hint(DashState state) =>
        state.Moving
            ? "place in slot 1-9   Esc cancel"
            : "arrows/digits select   J jump   V view   M mode   P place   D defrag   L link   Q quit";

    static List<SessionState> Overflow(List<SessionState> sessions) =>
        sessions.Where(s => s.Slot is < 1 or > 9).OrderBy(Replay.DisplayName).ThenBy(s => s.SessionId).ToList();

    static void MoveSelection(List<SessionState> sessions, DashState state, int delta)
    {
        state.SlotDigits = "";
        if (state.Stable)
        {
            MoveStableSelection(sessions, state, delta);
            return;
        }

        SelectIndex(sessions, state, state.Selected + delta);
    }

    static void MoveStableSelection(List<SessionState> sessions, DashState state, int delta)
    {
        var overflow = Overflow(sessions);
        if (state.SelectedOverflow >= 0)
        {
            var next = state.SelectedOverflow + delta;
            if (next < 0)
            {
                state.SelectedOverflow = -1;
                SelectSlot(sessions, state, 9);
                return;
            }

            state.SelectedOverflow = Math.Min(next, Math.Max(overflow.Count - 1, 0));
            if (overflow.Count > 0)
                state.SelectedSessionId = overflow[state.SelectedOverflow].SessionId;
            return;
        }

        var slot = state.SelectedSlot + delta;
        if (slot > 9 && overflow.Count > 0)
        {
            state.SelectedOverflow = 0;
            state.SelectedSessionId = overflow[0].SessionId;
            return;
        }

        SelectSlot(sessions, state, slot);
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
        if (slot > 9)
            slot = 9;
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
        b.Key(key).Action(action, description);
        b.Shift().Key(key).Action(action, description);
    }

    static void BindLetter(InputBindingsBuilder b, Hex1bKey key, Action<InputBindingActionContext> action, string description)
    {
        b.Key(key).Action(action, description);
        b.Shift().Key(key).Action(action, description);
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
        public int SelectedSlot = 1;
        public int SelectedOverflow = -1;
        public bool Moving;
        public int PaneIndex;
        public string? SelectedSessionId;
        public string SlotDigits = "";
        public DateTimeOffset SlotDigitsAt;
        public Action? Invalidate;
        public List<DetectedPane> Panes = [];
    }
}
