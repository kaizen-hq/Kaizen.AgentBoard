using Hex1b;
using Hex1b.Automation;
using Hex1b.Input;
using Hex1b.Theming;
using Hex1b.Widgets;

internal static partial class Dashboard
{
    public static async Task<int> RunAsync(int? columns = null)
    {
        var store = new BoardStore();
        var prefs = store.ReadUi();
        var state = new DashState
        {
            Cards = prefs.View != "list",
            Stable = prefs.Mode != "missions",
            Columns = GridChoices().Contains(columns ?? prefs.Columns) ? columns ?? prefs.Columns : 0,
            SplashDone = Environment.GetEnvironmentVariable("BOARD_SPLASH") == "0"
        };

        Hex1bApp? app = null;
        // Redraw each second for ages and spinners, and every 40 ms while the splash animates.
        using var stopRefresh = new CancellationTokenSource();
        var refreshLoop = Task.Run(async () =>
        {
            try
            {
                while (true)
                {
                    await Task.Delay(state.SplashDone ? 1000 : 40, stopRefresh.Token);
                    app?.Invalidate();
                }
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
        stopRefresh.Cancel();
        try { await refreshLoop; } catch { }
        store.WriteUi(new UiPrefs
        {
            View = state.Cards ? "cards" : "list",
            Mode = state.Stable ? "stable" : "missions",
            Columns = state.Columns
        });
        return 0;
    }

    public static async Task<string> CaptureAsync(int width = 110, int height = 36)
    {
        var store = new BoardStore();
        var state = new DashState
        {
            SplashDone = Environment.GetEnvironmentVariable("BOARD_UI_SPLASH") != "1",
            SplashAtMs = int.TryParse(Environment.GetEnvironmentVariable("BOARD_UI_SPLASH_AT"), out var splashAt) ? splashAt : -1,
            Columns = int.TryParse(Environment.GetEnvironmentVariable("BOARD_UI_COLUMNS"), out var uiColumns) && GridChoices().Contains(uiColumns) ? uiColumns : 0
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
        var auto = new Hex1bTerminalAutomator(terminal, TimeSpan.FromSeconds(5));
        if (state.SplashAtMs >= 0)
        {
            // One frozen splash frame: draw it, read it, then skip the splash and quit.
            await Task.Delay(700);
            using var frame = auto.CreateSnapshot();
            var frameText = frame.GetScreenText();
            await auto.KeyAsync(Hex1bKey.Spacebar);
            await WaitForSplashEnd(state);
            await auto.KeyAsync(Hex1bKey.Q);
            await run;
            return frameText;
        }

        if (!state.SplashDone)
        {
            await auto.WaitUntilTextAsync("PRESS ANY KEY");
            await WaitForSplashEnd(state, TimeSpan.FromSeconds(15));
        }

        await auto.WaitUntilTextAsync("AGENT BOARD");
        if (int.TryParse(Environment.GetEnvironmentVariable("BOARD_UI_CLICK"), out var clickSlot))
        {
            using var before = auto.CreateSnapshot();
            var beforeText = before.GetScreenText();
            // A leading space keeps " 3  " from matching a version such as "0.7.3  " in the header.
            if (FindText(beforeText, $" {SlotTitle(clickSlot)}  ") is { } point)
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
            await auto.WaitUntilTextAsync("[?] help", TimeSpan.FromSeconds(2));
        }

        if (int.TryParse(Environment.GetEnvironmentVariable("BOARD_UI_GRID_KEYS"), out var gridKeys))
        {
            var expected = state.Columns;
            for (var i = 0; i < gridKeys; i++)
                expected = NextGrid(expected, 1);
            for (var i = 0; i < gridKeys; i++)
                await auto.KeyAsync(Hex1bKey.G);
            await auto.WaitUntilTextAsync(GridLabel(new DashState { Columns = expected }), TimeSpan.FromSeconds(2));
        }

        if (int.TryParse(Environment.GetEnvironmentVariable("BOARD_UI_SELECT"), out var pick) && pick is >= 1 and <= 9)
        {
            await auto.KeyAsync(DigitKey(pick));
            await auto.WaitUntilTextAsync($"▸ {SlotTitle(pick)}", TimeSpan.FromSeconds(2));
            await Task.Delay(200);
        }

        if (int.TryParse(Environment.GetEnvironmentVariable("BOARD_UI_DOWN"), out var downs))
        {
            for (var i = 0; i < downs; i++)
            {
                var target = state.SelectedSlot + CardColumns(state);
                await auto.KeyAsync(Hex1bKey.DownArrow);
                await auto.WaitUntilTextAsync($"▸ {SlotTitle(target)}", TimeSpan.FromSeconds(2));
            }
            await Task.Delay(200);
        }

        if (Environment.GetEnvironmentVariable("BOARD_UI_JUMP") is { } jump && jump != "")
        {
            // J jumps from the selected card; with no unique pane the picker asks the operator to choose.
            await auto.KeyAsync(Hex1bKey.J);
            if (jump == "none")
                await Task.Delay(500);
            else
                await auto.WaitUntilTextAsync("Choose a Ghostty pane", TimeSpan.FromSeconds(15));
            if (jump == "cancel")
            {
                await auto.EscapeAsync();
                await auto.WaitUntilTextAsync("[?] help", TimeSpan.FromSeconds(5));
            }
        }

        if (Environment.GetEnvironmentVariable("BOARD_UI_LINK") is { } link && link != "")
        {
            // L opens the pane picker; "keys" then moves in it and cancels back to the board.
            await auto.KeyAsync(Hex1bKey.L);
            await auto.WaitUntilTextAsync("Enter confirm", TimeSpan.FromSeconds(15));
            if (link == "enter")
            {
                // Choose the second pane and confirm: the link must be that pane, not the focused row.
                await auto.KeyAsync(Hex1bKey.DownArrow);
                await Task.Delay(200);
                await auto.KeyAsync(Hex1bKey.Enter);
                await auto.WaitUntilTextAsync("[?] help", TimeSpan.FromSeconds(5));
            }
            else if (link == "keys")
            {
                await auto.KeyAsync(Hex1bKey.DownArrow);
                await auto.KeyAsync(Hex1bKey.UpArrow);
                await auto.EscapeAsync();
                await auto.WaitUntilTextAsync("[?] help", TimeSpan.FromSeconds(2));
            }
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

        if (Environment.GetEnvironmentVariable("BOARD_UI_KEYS") is { Length: > 0 } keys)
        {
            // A comma list of keys, for example "?,esc" or "enter,esc", each followed by a short pause.
            foreach (var key in keys.Split(',', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries))
            {
                switch (key)
                {
                    case "esc": await auto.EscapeAsync(); break;
                    case "enter": await auto.KeyAsync(Hex1bKey.Enter); break;
                    case "down": await auto.KeyAsync(Hex1bKey.DownArrow); break;
                    case "up": await auto.KeyAsync(Hex1bKey.UpArrow); break;
                    case "right": await auto.KeyAsync(Hex1bKey.RightArrow); break;
                    default: await auto.TypeAsync(key); break;
                }
                await Task.Delay(300);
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

    // The footer shows during the splash scroll, so wait on the splash itself, not on screen text;
    // a key sent while the splash runs only skips it.
    static async Task WaitForSplashEnd(DashState state, TimeSpan? timeout = null)
    {
        var until = DateTimeOffset.UtcNow + (timeout ?? TimeSpan.FromSeconds(3));
        while (!state.SplashDone && DateTimeOffset.UtcNow < until)
            await Task.Delay(20);
        state.Invalidate?.Invoke();
        await Task.Delay(300);
    }

    static (int X, int Y)? FindText(string screen, string needle)
    {
        var lines = screen.Replace("\r", "", StringComparison.Ordinal).Split('\n');
        // Line 0 is the header, whose version number can contain a slot number.
        for (var y = 1; y < lines.Length; y++)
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

    // Spinners redraw many times a second; replay the store at most every ViewMaxAgeMs.
    const int ViewMaxAgeMs = 250;

    static BoardView CurrentView(BoardStore store, DashState state)
    {
        var now = Environment.TickCount64;
        if (state.View is null || now - state.ViewAt >= ViewMaxAgeMs)
        {
            state.View = Replay.Build(store);
            state.ViewAt = now;
        }

        return state.View;
    }

    // Hex1b reuses layout nodes by position, and a reused root kept the old screen's layout: after
    // help or Details closed, the card panel stayed as short as the old screen's part. When the screen
    // changes, the root switches between two equal wrapper types, so Hex1b builds a fresh tree.
    static Hex1bWidget Build(RootContext ctx, BoardStore store, DashState state)
    {
        var widget = BuildScreen(ctx, store, state);
        var screen = state.Help ? "help" : state.Picker ? "picker" : state.Details ? "details" : state.Cards ? "cards" : "list";
        if (!state.SplashDone)
            screen = "splash";
        if (screen != state.Screen)
        {
            state.Screen = screen;
            state.FreshRoot = !state.FreshRoot;
        }

        return state.FreshRoot ? ctx.Padding(0, 0, widget) : ctx.ThemePanel(theme => theme, widget);
    }

    static Hex1bWidget BuildScreen(RootContext ctx, BoardStore store, DashState state)
    {
        RefreshLayoutSize(state);
        if (!state.SplashDone && BuildSplash(ctx, store, state) is { } splash)
            return splash;
        var view = CurrentView(store, state);
        var live = Replay.Live(view.Sessions);
        var sessions = Order(live, state.Stable);
        var overflow = Overflow(sessions);
        state.OverflowCount = overflow.Count;
        var overflowLayout = MeasureOverflow(state, overflow.Count);
        state.OverflowItemRows = overflowLayout.ItemRows;
        state.OverflowColumns = overflowLayout.ColumnsFit;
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
                v.Text($"AGENT BOARD {BoardVersion.Value}"),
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

            state.NoPane = !Replay.HasOwnPane(selected);
            children.Add(Footer(v, state));
            return children.ToArray();
        }).InputBindings(b => BindBoard(b, sessions, state, selected));
    }

    static Hex1bWidget BuildCards(WidgetContext<VStackWidget> ctx, List<SessionState> sessions, SessionState? selected, DashState state)
    {
        if (state.Stable)
        {
            var overflow = Overflow(sessions);
            var grid = Grid(state);
            FollowSelection(state, grid);
            return ctx.VStack(v =>
            {
                var children = new List<Hex1bWidget>
                {
                    CardGrid(v, grid, BoardStore.SlotCount, (w, i, size) =>
                    {
                        var slot = i + 1;
                        var session = sessions.Find(s => s.Slot == slot);
                        var marked = state.SelectedOverflow < 0 && slot == state.SelectedSlot;
                        var card = session is null
                            ? EmptyCard(w, slot, marked, size)
                            : Card(w, session, marked, size);
                        var clickedSlot = slot;
                        var clicked = session;
                        return Clickable(w, card, () => ClickSlot(sessions, state, clickedSlot, clicked));
                    }, state.GridTop, state.GridLeft)
                };
                if (overflow.Count > 0)
                    children.Add(BuildOverflow(v, overflow, sessions, state, cards: true));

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
                    children.Add(SectionGrid(v, cards, sessions, selected, state));
                    group.Clear();
                }

                section = next;
                group.Add(session);
            }

            if (section is not null)
            {
                children.Add(v.Text(section.ToUpperInvariant()));
                var cards = group.ToList();
                children.Add(SectionGrid(v, cards, sessions, selected, state));
            }

            return children.ToArray();
        });
    }

    readonly record struct CardSize(int Width, int Height);

    // VisibleRows and VisibleColumns: how much of a fixed grid fits; the rest scrolls with a scroll bar.
    readonly record struct GridLayout(int Columns, int Rows, CardSize Card, int Margin, int VisibleRows, int VisibleColumns)
    {
        public bool Tall => Rows > VisibleRows;
        public bool Wide => Columns > VisibleColumns;
    }

    // The auto grid flows cards of this size.
    const int MinCardWidth = 34;
    const int MinCardHeight = 7;
    // A fixed grid sizes its cards to the window, between these limits. Below the floor it scrolls:
    // 12 columns hold the shortest title (" ▸ 10 ! ") with a border cell on each side, and a few
    // letters of the name; 3 rows hold the name.
    const int FloorCardWidth = 12;
    const int FloorCardHeight = 3;
    const int MaxCardWidth = 72;
    const int MaxCardHeight = 14;

    // 0 is auto; otherwise a divisor of the slot count, so every row of the grid is full.
    static int[] GridChoices() =>
        [0, .. Enumerable.Range(1, BoardStore.SlotCount).Where(n => BoardStore.SlotCount % n == 0)];

    public static int[] GridValues() => GridChoices();

    static int NextGrid(int current, int step)
    {
        var choices = GridChoices();
        var index = Math.Max(0, Array.IndexOf(choices, current));
        return choices[((index + step) % choices.Length + choices.Length) % choices.Length];
    }

    static string GridLabel(DashState state) =>
        state.Columns <= 0 ? "auto" : $"{state.Columns}×{BoardStore.SlotCount / state.Columns}";

    static GridLayout Grid(DashState state)
    {
        var width = state.LayoutWidth > 0 ? state.LayoutWidth : 110;
        var height = state.LayoutHeight > 0 ? state.LayoutHeight : 36;
        var band = MeasureOverflow(state, state.OverflowCount).BandHeight;
        var avail = Math.Max(1, height - 2 - HintLines(state).Length - band);
        var min = new CardSize(MinCardWidth, MinCardHeight);
        if (state.Columns <= 0)
        {
            // Each card takes one more cell to its right and below it.
            var auto = ColumnsForWidth(width);
            if ((BoardStore.SlotCount + auto - 1) / auto * (MinCardHeight + 1) > avail)
                auto = ColumnsForWidth(width - 1);
            var autoRows = (BoardStore.SlotCount + auto - 1) / auto;
            if (state.OverflowCount > 0)
            {
                // Keep every card row on screen when the overflow list needs a band under the board.
                var autoHeight = Math.Clamp(avail / autoRows - 1, FloorCardHeight, MinCardHeight);
                var autoCard = new CardSize(MinCardWidth, autoHeight);
                var autoVisible = Math.Max(1, avail / (autoHeight + 1));
                if (autoRows > autoVisible)
                    auto = ColumnsForWidth(Math.Max(1, width - 1));
                autoRows = (BoardStore.SlotCount + auto - 1) / auto;
                autoHeight = Math.Clamp(avail / autoRows - 1, FloorCardHeight, MinCardHeight);
                autoCard = new CardSize(MinCardWidth, autoHeight);
                autoVisible = Math.Max(1, avail / (autoHeight + 1));
                return new GridLayout(auto, autoRows, autoCard, 0, Math.Min(autoVisible, autoRows), auto);
            }

            return new GridLayout(auto, autoRows, min, 0, autoRows, auto);
        }

        var columns = state.Columns;
        var rows = BoardStore.SlotCount / columns;
        CardSize Fit(int usable)
        {
            // The requested grid fits whenever its cards can stay at or above the floor.
            var w = Math.Clamp(usable / columns - 1, FloorCardWidth, MaxCardWidth);
            var h = Math.Clamp(avail / rows - 1, FloorCardHeight, MaxCardHeight);
            return new CardSize(w, h);
        }

        var usable = width;
        var card = Fit(usable);
        var visibleRows = Math.Max(1, avail / (card.Height + 1));
        if (rows > visibleRows)
        {
            // The vertical scroll bar takes the last column.
            usable = width - 1;
            card = Fit(usable);
            visibleRows = Math.Max(1, avail / (card.Height + 1));
        }

        var visibleColumns = Math.Clamp(usable / (card.Width + 1), 1, columns);
        if (columns > visibleColumns)
            // The horizontal scroll bar takes a row.
            visibleRows = Math.Max(1, (avail - 1) / (card.Height + 1));
        var used = visibleColumns * (card.Width + 1);
        return new GridLayout(columns, rows, card, Math.Max(0, (usable - used) / 2),
            Math.Min(visibleRows, rows), visibleColumns);
    }

    // Rows of exactly `columns` cells. A fixed grid larger than the screen does not shrink: it shows
    // the part around the selection, with a scroll bar for each direction that does not fit.
    static Hex1bWidget CardGrid<TParent>(WidgetContext<TParent> ctx, GridLayout grid, int count,
        Func<WidgetContext<HStackWidget>, int, CardSize, Hex1bWidget> cell, int top = 0, int left = 0)
        where TParent : Hex1bWidget
    {
        var rows = (count + grid.Columns - 1) / grid.Columns;
        var showRows = grid.Tall ? grid.VisibleRows : rows;
        var showColumns = grid.Wide ? grid.VisibleColumns : grid.Columns;
        top = Math.Clamp(top, 0, Math.Max(0, rows - showRows));
        left = Math.Clamp(left, 0, Math.Max(0, grid.Columns - showColumns));
        var cellHeight = grid.Card.Height + 1;
        var cellWidth = grid.Card.Width + 1;

        Hex1bWidget body = ctx.VStack(v => Enumerable.Range(top, Math.Min(showRows, rows - top)).Select(row =>
            (Hex1bWidget)v.HStack(h =>
            {
                var cells = new List<Hex1bWidget>();
                if (grid.Margin > 0)
                    cells.Add(h.Text("").FixedWidth(grid.Margin));
                for (var column = left; column < left + showColumns; column++)
                {
                    var i = row * grid.Columns + column;
                    if (i < count)
                        cells.Add(h.Padding(0, 1, 0, 1, cell(h, i, grid.Card)));
                }
                return cells.ToArray();
            })).ToArray());

        if (grid.Tall)
        {
            var grown = body.FixedWidth(grid.Margin + showColumns * cellWidth);
            body = ctx.HStack(h =>
            [
                grown,
                h.VScrollbar(rows * cellHeight, showRows * cellHeight, top * cellHeight)
                    .FixedWidth(1).FixedHeight(showRows * cellHeight)
            ]);
        }
        if (grid.Wide)
            body = ctx.VStack(v =>
            [
                body,
                v.HScrollbar(grid.Columns * cellWidth, showColumns * cellWidth, left * cellWidth).FixedWidth(showColumns * cellWidth)
            ]);
        return body;
    }

    // Move the visible part of a fixed grid only as far as needed to show the selected slot.
    static void FollowSelection(DashState state, GridLayout grid)
    {
        var index = Math.Clamp(state.SelectedSlot, 1, BoardStore.SlotCount) - 1;
        var row = index / grid.Columns;
        var column = index % grid.Columns;
        if (row < state.GridTop)
            state.GridTop = row;
        else if (row >= state.GridTop + grid.VisibleRows)
            state.GridTop = row - grid.VisibleRows + 1;
        if (column < state.GridLeft)
            state.GridLeft = column;
        else if (column >= state.GridLeft + grid.VisibleColumns)
            state.GridLeft = column - grid.VisibleColumns + 1;
        state.GridTop = Math.Clamp(state.GridTop, 0, Math.Max(0, grid.Rows - grid.VisibleRows));
        state.GridLeft = Math.Clamp(state.GridLeft, 0, Math.Max(0, grid.Columns - grid.VisibleColumns));
    }

    static Hex1bWidget SectionGrid(WidgetContext<VStackWidget> ctx, List<SessionState> cards, List<SessionState> sessions, SessionState? selected, DashState state) =>
        CardGrid(ctx, Grid(state) with { VisibleRows = int.MaxValue, VisibleColumns = int.MaxValue }, cards.Count, (w, i, size) =>
        {
            var session = cards[i];
            var marked = session.SessionId == selected?.SessionId;
            return Clickable(w, Card(w, session, marked, size), () => ClickSession(sessions, state, session));
        });

    static Hex1bWidget Card<TParent>(WidgetContext<TParent> ctx, SessionState session, bool selected, CardSize size)
        where TParent : Hex1bWidget
    {
        var label = Replay.PrimaryLabel(session);
        var color = StateColor(label);
        var title = CardTitle(session.Slot, label, selected, size.Width, Replay.AutoReviewed(session) ? " " + AutoReviewMark : "");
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
                var inner = size.Width - 2;
                var lines = size.Height - 2;
                var now = Wrap(Replay.NowLine(session), inner);
                Hex1bWidget meter = label == "WORKING"
                    ? card.HStack(h => [h.Spinner(), h.Text(" working")])
                    : card.Text(Replay.AutoReviewed(session)
                        ? $"{StateMark(label)} {label.ToLowerInvariant()}  {AutoReviewMark} auto-review"
                        : $"{StateMark(label)} {label.ToLowerInvariant()}");

                var nowText = now.Count > 0 ? now[0] : "";
                var sub = Replay.IsSubagent(session);
                var name = sub ? "↳ " + Replay.DisplayName(session) : Replay.DisplayName(session);
                // A short card keeps the most important lines: name, state, now, client and age, task.
                if (lines < 5)
                {
                    var shortRows = new List<Hex1bWidget>();
                    if (lines >= 4)
                        shortRows.Add(card.Text(sub ? Replay.ParentLine(session) : ClientAge(session, Math.Max(1, inner - 2))).Ellipsis());
                    shortRows.Add(card.Text(name).Ellipsis());
                    if (lines >= 3)
                        shortRows.Add(card.Text(nowText).Ellipsis());
                    if (lines >= 2)
                        shortRows.Add(meter);
                    return shortRows.ToArray();
                }

                var rows = new List<Hex1bWidget>
                {
                    card.Text(ClientAge(session, inner - 2)).Ellipsis(),
                    card.Text(name).Ellipsis(),
                    card.Text(sub ? Replay.ParentLine(session) : Replay.TaskLine(session)).Ellipsis(),
                    card.Text(nowText).Ellipsis()
                };
                foreach (var extra in ExtraLines(session, now, inner).Take(Math.Max(0, lines - 5)))
                    rows.Add(card.Text(extra).Ellipsis());
                while (rows.Count < lines - 1)
                    rows.Add(card.Text(""));
                rows.Add(meter);
                return rows.ToArray();
            }).Title(title).FixedWidth(size.Width).FixedHeight(size.Height)
        ).FixedWidth(size.Width).FixedHeight(size.Height);
    }

    // Lines a taller card can add: progress, the rest of a long question or status, then the project.
    static IEnumerable<string> ExtraLines(SessionState session, List<string> now, int inner)
    {
        if (session.ProgressCurrent is not null)
            yield return ProgressBar(session, inner);
        foreach (var line in now.Skip(1))
            yield return line;
        if (!string.IsNullOrWhiteSpace(session.Project))
            yield return $"▸ {session.Project}";
    }

    static string ProgressBar(SessionState session, int inner)
    {
        var text = Progress(session);
        if (session.ProgressTotal is not { } total || total <= 0)
            return text;
        var barWidth = Math.Max(4, inner - text.Length - 3);
        var filled = (int)Math.Round(barWidth * Math.Clamp(session.ProgressCurrent!.Value / total, 0, 1));
        return $"[{new string('█', filled)}{new string('·', barWidth - filled)}] {text}";
    }

    // Word wrap at the card width; a word longer than the line is cut.
    static List<string> Wrap(string text, int width)
    {
        var lines = new List<string>();
        if (string.IsNullOrWhiteSpace(text) || width <= 0)
            return lines;
        var line = "";
        foreach (var word in text.Split(' ', StringSplitOptions.RemoveEmptyEntries))
        {
            var rest = word;
            while (rest.Length > width)
            {
                if (line.Length > 0)
                {
                    lines.Add(line);
                    line = "";
                }
                lines.Add(rest[..width]);
                rest = rest[width..];
            }

            if (line.Length == 0)
                line = rest;
            else if (line.Length + 1 + rest.Length <= width)
                line += " " + rest;
            else
            {
                lines.Add(line);
                line = rest;
            }
        }

        if (line.Length > 0)
            lines.Add(line);
        return lines;
    }

    static Hex1bWidget EmptyCard<TParent>(WidgetContext<TParent> ctx, int slot, bool selected, CardSize size)
        where TParent : Hex1bWidget
    {
        var color = selected ? Hex1bColor.White : Hex1bColor.DarkGray;
        var title = CardTitle(slot, "EMPTY", selected, size.Width);
        return ctx.ThemePanel(
            theme => theme
                .Set(GlobalTheme.ForegroundColor, color)
                .Set(BorderTheme.BorderColor, color)
                .Set(BorderTheme.TitleColor, color),
            ctx.Border(card => Enumerable.Range(0, size.Height - 2)
                .Select(row => row == Math.Min(1, size.Height - 3) ? card.Center(card.Text("·")) : (Hex1bWidget)card.Text(""))
                .ToArray()).Title(title).FixedWidth(size.Width).FixedHeight(size.Height)
        ).FixedWidth(size.Width).FixedHeight(size.Height);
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
                    var line = $"{mark} ● [{session.Slot}] {label,-8} {session.Client ?? "-",-8} {ListName(session)}  {Replay.SummaryLine(session)}  {Age(session)}";
                    var row = v.ThemePanel(
                        theme => theme.Set(GlobalTheme.ForegroundColor, StateColor(label)),
                        v.Text(line).Ellipsis());
                    children.Add(Clickable(v, row, () => ClickSlot(sessions, state, clickedSlot, clicked)));
                }

                var overflow = Overflow(sessions);
                if (overflow.Count > 0)
                    children.Add(BuildOverflow(v, overflow, sessions, state, cards: false));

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

        // No InputOverride here: wrapped in WithoutCardKeys, the picker drew two frames and then
        // Hex1b drew nothing more and took no keys. The global Enter binding still wins over the
        // focused pane row, so Enter links the pane marked with ▸.
        return ctx.VStack(outer => [outer.Border(v =>
        {
            var lines = new List<Hex1bWidget>
            {
                v.Text(state.FocusOnConfirm
                    ? $"Choose a Ghostty pane for slot {selected.Slot}"
                    : $"Link slot {selected.Slot} to a Ghostty pane"),
                v.Text("Enter confirm   Esc cancel   U unlink   R refresh")
            };
            if (state.PaneMatches > 0)
                lines.Add(v.Text(state.PaneMatches == 1
                    ? "1 pane matches this session. It is first."
                    : $"{state.PaneMatches} panes match this session. They are first."));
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
        }).Title(" panes ").FillHeight()]).InputBindings(b =>
        {
            b.Key(Hex1bKey.Escape).Global().Action(() => state.Picker = false, "Cancel");
            b.Key(Hex1bKey.DownArrow).Global().Action(() => state.PaneIndex++, "Next");
            b.Key(Hex1bKey.UpArrow).Global().Action(() => state.PaneIndex--, "Prev");
            BindLetter(b, Hex1bKey.R, () => { LoadPanes(state, selected); state.PaneIndex = 0; }, "Refresh");
            BindLetter(b, Hex1bKey.U, () => { Navigation.Unlink(selected.SessionId); state.View = null; }, "Unlink");
            b.Key(Hex1bKey.Enter).Global().Action(() =>
            {
                if (state.PaneIndex < 0 || state.PaneIndex >= state.Panes.Count)
                    return;
                var pane = state.Panes[state.PaneIndex];
                if (!Navigation.Link(selected.SessionId, pane))
                    return;
                state.View = null;
                if (state.FocusOnConfirm && pane.TerminalId is { } id)
                    Navigation.FocusGhostty(id);
                state.Picker = false;
            }, "Confirm");
            BindLetter(b, Hex1bKey.Q, c => c.RequestStop(), "Quit");
        });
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
        b.Key(Hex1bKey.G).Global().Action(() => state.Columns = NextGrid(state.Columns, 1), "Grid");
        b.Shift().Key(Hex1bKey.G).Global().Action(() => state.Columns = NextGrid(state.Columns, -1), "Grid");
        if (Navigation.HasGhostty)
        {
            BindLetter(b, Hex1bKey.J, () => JumpSelected(state, selected), "Jump");
            b.Key(Hex1bKey.Spacebar).Global().Action(() => JumpSelected(state, selected), "Jump");
        }
        BindLetter(b, Hex1bKey.D, () => new BoardStore().Defrag(), "Defrag");
        BindLetter(b, Hex1bKey.X, () =>
        {
            if (selected is not null && selected.Slot is >= 1 and <= BoardStore.SlotCount)
                new BoardStore().Unslot(selected.SessionId);
        }, "Unslot");
        BindLetter(b, Hex1bKey.P, () =>
        {
            if (!string.IsNullOrWhiteSpace(state.SelectedSessionId))
                state.Moving = true;
        }, "Place");
        if (Navigation.HasGhostty)
        {
            BindLetter(b, Hex1bKey.L, () =>
            {
                if (Replay.HasOwnPane(selected))
                    OpenPicker(state, selected, focus: false);
            }, "Link");
        }
        BindHelp(b, state);
    }

    static Hex1bWidget HeaderBar(WidgetContext<VStackWidget> ctx, int need, int working, int ready, DashState state) =>
        ctx.InfoBar(bar =>
        [
            bar.Section($" AGENT BOARD {BoardVersion.Value}", Hex1bColor.Black, Hex1bColor.Cyan),
            bar.Divider("  "),
            bar.Section($"{need} need you", Hex1bColor.Black, need > 0 ? Hex1bColor.Yellow : Hex1bColor.Gray),
            bar.Divider("  "),
            bar.Section($"{working} working", Hex1bColor.Black, Hex1bColor.Cyan),
            bar.Divider("  "),
            bar.Section($"{ready} ready", Hex1bColor.Black, Hex1bColor.Green),
            bar.Divider("  "),
            bar.Section($"{(state.Cards ? "cards" : "list")} · {(state.Stable ? "stable" : "missions")}{(state.Cards ? " · " + GridLabel(state) : "")}"),
            ..HostLoadSections(bar, state)
        ]);

    static Hex1bWidget HelpHeader(WidgetContext<VStackWidget> ctx, DashState state) =>
        ctx.InfoBar(bar =>
        [
            bar.Section($" AGENT BOARD {BoardVersion.Value}", Hex1bColor.Black, Hex1bColor.Cyan),
            bar.Divider("  "),
            bar.Section("help"),
            ..HostLoadSections(bar, state)
        ]);

    static Hex1b.Widgets.IInfoBarChild[] HostLoadSections(Hex1b.Widgets.InfoBarContext bar, DashState state)
    {
        var width = state.LayoutWidth > 0 ? state.LayoutWidth : 110;
        if (width < 64)
            return [];
        return
        [
            bar.Spacer(),
            bar.Section(HostLoad.HeaderText() + " ")
        ];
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
            HelpHeader(v, state),
            v.Padding(2, 1, v.VStack(body =>
            [
                HelpLogo(body, state),
                body.Text("Watch Grok, Claude, and Codex from one terminal."),
                body.Text("Board never types into an agent pane."),
                body.Text(""),
                body.Text("States"),
                body.Text("  ! BLOCKED, QUESTION, APPROVAL, FAILED"),
                body.Text("  ● WORKING"),
                body.Text("  · STALE after thirty quiet minutes, then WORKING again on new activity"),
                body.Text("  ✓ READY for twenty minutes, then IDLE"),
                body.Text("  · EMPTY"),
                body.Text(""),
                body.Text("Slots"),
                body.Text("  A live session keeps its slot. An ended session frees it."),
                body.Text("  Select with 1-9, 0 for 10, - for 11, and = for 12."),
                body.Text("  A thirteenth live session waits in OVERFLOW."),
                body.Text("  The overflow list fills down to the footer, then to the right."),
                body.Text("  Codex memory agents stay in the list and take no slot."),
                body.Text("  A subagent starts in the list. P or a slot key can place it."),
                body.Text("  A list session with no report for an hour leaves the board."),
                body.Text("  X removes the selected agent from its slot. New activity takes the first free slot."),
                body.Text(""),
                body.Text("Keys"),
                body.Text("  Arrows and slot keys select. Enter opens Details."),
                body.Text(Navigation.HasGhostty
                    ? "  Click, J, or Space jumps. L links a Ghostty pane and leaves focus here."
                    : "  Click selects a card."),
                body.Text("  P places or swaps. D defrags. X unslots. V cards/list. M stable/missions."),
                body.Text("  G changes the card grid: auto, or 1, 2, 3, 4, 6, 12 columns. Shift+G goes back."),
                body.Text("  ? help. Esc closes help or Details. Q quit."),
                body.Text(""),
                body.Text("© 2026 Kaizenio, Inc."),
                body.Text("Esc close   Q quit")
            ]))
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
            // Four rows high, and as many columns as keep the image's shape for this terminal's cells.
            var height = 4;
            var shape = TerminalCell.Shape();
            var width = Math.Max(1, (int)Math.Round(height * shape * logo.Width / logo.Height));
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
                height);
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
        if (session is not null && Navigation.HasGhostty)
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

        if (Navigation.HasGhostty)
            JumpSelected(state, session);
    }

    static void JumpSelected(DashState state, SessionState? selected)
    {
        if (!Replay.HasOwnPane(selected))
            return;
        if (Navigation.TryJump(selected) != JumpOutcome.Focused)
            OpenPicker(state, selected, focus: true);
    }

    static void OpenPicker(DashState state, SessionState session, bool focus)
    {
        LoadPanes(state, session);
        state.Picker = true;
        state.FocusOnConfirm = focus;
        state.PaneIndex = 0;
    }

    // Matching panes come first, so the mark starts on the first match.
    static void LoadPanes(DashState state, SessionState session) =>
        (state.Panes, state.PaneMatches) = Navigation.PickerOrder(session, Navigation.Discover());

    static Hex1bColor StateColor(string label) => label switch
    {
        "BLOCKED" => Hex1bColor.FromRgb(255, 80, 80),
        "QUESTION" => Hex1bColor.Yellow,
        "APPROVAL" => Hex1bColor.Magenta,
        "FAILED" => Hex1bColor.Red,
        "READY" => Hex1bColor.Green,
        "WORKING" => Hex1bColor.Cyan,
        "STALE" => Hex1bColor.FromRgb(110, 110, 110),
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

    static string ListName(SessionState session) =>
        Replay.IsSubagent(session) ? $"↳ {Replay.DisplayName(session)} ({Replay.ParentLine(session)})" : Replay.DisplayName(session);

    // An empty slot or a subagent has no pane of its own, so J and L show in dark gray and do nothing.
    static readonly string[] PaneHints = ["[J] jump", "[L] link"];

    static Hex1bWidget Footer(WidgetContext<VStackWidget> ctx, DashState state) =>
        ctx.VStack(v => HintLines(state).Select(line => FooterLine(v, line, state.NoPane && !state.Moving)).ToArray());

    static Hex1bWidget FooterLine(WidgetContext<VStackWidget> v, string line, bool dimPane)
    {
        if (!dimPane || !PaneHints.Any(h => line.Contains(h, StringComparison.Ordinal)))
            return v.Text(line);
        var parts = new List<(string Text, bool Dim)>();
        var rest = line;
        while (rest.Length > 0)
        {
            var hits = PaneHints.Select(h => (Hint: h, At: rest.IndexOf(h, StringComparison.Ordinal))).Where(x => x.At >= 0).ToList();
            if (hits.Count == 0)
            {
                parts.Add((rest, false));
                break;
            }
            var first = hits.MinBy(x => x.At);
            if (first.At > 0)
                parts.Add((rest[..first.At], false));
            parts.Add((first.Hint, true));
            rest = rest[(first.At + first.Hint.Length)..];
        }
        return v.HStack(h => parts.Select(p => p.Dim
            ? (Hex1bWidget)h.ThemePanel(theme => theme.Set(GlobalTheme.ForegroundColor, Hex1bColor.DarkGray), h.Text(p.Text))
            : h.Text(p.Text)).ToArray());
    }

    static string[] HintLines(DashState state)
    {
        var width = Math.Max(1, state.LayoutWidth > 0 ? state.LayoutWidth : 110);
        return StretchHint(HintItems(state), width);
    }

    static string[] HintItems(DashState state)
    {
        if (state.Moving)
            return ["place in slot", "[1-9]", "[0]", "[-]", "[=]", "[Esc] cancel"];

        var items = new List<string> { "[↑↓←→][1-9 0-=] select" };
        if (Navigation.HasGhostty)
            items.Add("[J] jump");
        items.AddRange(["[↵] open", "[V] view", "[M] mode", "[G] grid", "[P] place", "[D] defrag", "[X] unslot"]);
        if (Navigation.HasGhostty)
            items.Add("[L] link");
        items.AddRange(["[?] help", "[Q] quit"]);
        return items.ToArray();
    }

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

    // The full title, or a shorter one for a narrow card: first without the slot key hint,
    // then with the state symbol only. Each keeps at least one border cell on both sides.
    static string CardTitle(int slot, string label, bool selected, int width = MinCardWidth, string extra = "")
    {
        var mark = selected ? "▸" : " ";
        var room = width - 4;
        var full = $" {mark} {SlotTitle(slot)}  {StateMark(label)} {label}{extra} ";
        if (full.Length <= room)
            return full;
        var noKey = $" {mark} {slot}  {StateMark(label)} {label}{extra} ";
        if (noKey.Length <= room)
            return noKey;
        return $" {mark} {slot} {StateMark(label)}{extra} ";
    }

    static string SlotTitle(int slot) => slot switch
    {
        10 => "10 [0]",
        11 => "11 [-]",
        12 => "12 [=]",
        _ => slot.ToString()
    };

    // Marks an approval that Codex's auto-review decides; the card stays purple.
    const string AutoReviewMark = "🤖";

    static string StateMark(string label) => label switch
    {
        "BLOCKED" or "QUESTION" or "APPROVAL" or "FAILED" => "!",
        "WORKING" => "●",
        "STALE" => "○",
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

    static string ClientAge(SessionState session, int width = 30)
    {
        var client = session.Client ?? "agent";
        var age = Age(session);
        var gap = Math.Max(1, width - client.Length - age.Length);
        return client + new string(' ', gap) + age;
    }

    static List<SessionState> Overflow(List<SessionState> sessions) =>
        sessions.Where(s => s.Slot is < 1 or > BoardStore.SlotCount).OrderBy(Replay.DisplayName).ThenBy(s => s.SessionId).ToList();

    const int OverflowMinColumnWidth = 28;

    readonly record struct OverflowLayout(int BandHeight, int ItemRows, int ColumnsFit, int ColumnWidth);

    // Fill one column down to the footer, then open the next column to the right.
    static OverflowLayout MeasureOverflow(DashState state, int count)
    {
        if (count <= 0)
            return default;

        var width = state.LayoutWidth > 0 ? state.LayoutWidth : 110;
        var height = state.LayoutHeight > 0 ? state.LayoutHeight : 36;
        var avail = Math.Max(1, height - 2 - HintLines(state).Length);
        var maxBand = Math.Max(2, avail - MinCardArea(state, width));
        var itemRows = Math.Min(count, Math.Max(1, maxBand - 1));
        var columnWidth = OverflowColumnWidth(width);
        var columnsFit = Math.Max(1, width / columnWidth);
        return new OverflowLayout(1 + itemRows, itemRows, columnsFit, columnWidth);
    }

    static int MinCardArea(DashState state, int width)
    {
        if (!state.Cards)
            return Math.Min(BoardStore.SlotCount, 6);

        var columns = state.Columns <= 0 ? ColumnsForWidth(width) : state.Columns;
        var rows = (BoardStore.SlotCount + columns - 1) / columns;
        return rows * (FloorCardHeight + 1);
    }

    static int OverflowColumnWidth(int width)
    {
        var columns = Math.Max(1, width / OverflowMinColumnWidth);
        return Math.Max(1, width / columns);
    }

    static Hex1bWidget BuildOverflow(WidgetContext<VStackWidget> ctx, List<SessionState> overflow, List<SessionState> sessions, DashState state, bool cards)
    {
        var layout = MeasureOverflow(state, overflow.Count);
        var columnsNeeded = (overflow.Count + layout.ItemRows - 1) / layout.ItemRows;
        var groups = (columnsNeeded + layout.ColumnsFit - 1) / layout.ColumnsFit;
        var width = state.LayoutWidth > 0 ? state.LayoutWidth : 110;
        return ctx.VStack(v =>
        {
            var children = new List<Hex1bWidget> { v.Text("OVERFLOW") };
            for (var group = 0; group < groups; group++)
            {
                var groupStart = group * layout.ColumnsFit;
                var groupColumns = Math.Min(layout.ColumnsFit, columnsNeeded - groupStart);
                var columnsForWidth = columnsNeeded <= layout.ColumnsFit ? columnsNeeded : layout.ColumnsFit;
                var columnWidth = Math.Max(1, width / Math.Max(1, columnsForWidth));
                children.Add(v.HStack(h =>
                {
                    var cells = new List<Hex1bWidget>();
                    for (var column = 0; column < groupColumns; column++)
                    {
                        var columnIndex = groupStart + column;
                        cells.Add(h.VStack(col =>
                        {
                            var rows = new List<Hex1bWidget>();
                            for (var row = 0; row < layout.ItemRows; row++)
                            {
                                var i = columnIndex * layout.ItemRows + row;
                                if (i >= overflow.Count)
                                    break;
                                rows.Add(OverflowRow(col, overflow[i], sessions, state, i, cards, columnWidth));
                            }
                            return rows.ToArray();
                        }).FixedWidth(columnWidth));
                    }
                    return cells.ToArray();
                }));
            }

            return children.ToArray();
        });
    }

    static Hex1bWidget OverflowRow<TParent>(WidgetContext<TParent> ctx, SessionState session, List<SessionState> sessions, DashState state, int index, bool cards, int width)
        where TParent : Hex1bWidget
    {
        var mark = state.SelectedOverflow == index ? "▸" : " ";
        var label = Replay.PrimaryLabel(session);
        var text = cards
            ? $"{mark} {label,-8} {session.Client ?? "-",-8} {Replay.DisplayName(session)}  {Replay.SummaryLine(session)}"
            : $"{mark} ● [--] {label,-8} {session.Client ?? "-",-8} {ListName(session)}  {Replay.SummaryLine(session)}  {Age(session)}";
        var row = ctx.ThemePanel(
            theme => theme.Set(GlobalTheme.ForegroundColor, StateColor(label)),
            ctx.Text(text).Ellipsis());
        return Clickable(ctx, row, () => ClickSession(sessions, state, session)).FixedWidth(width);
    }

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
            var itemRows = Math.Max(1, state.OverflowItemRows);
            var next = vertical
                ? state.SelectedOverflow + delta
                : state.SelectedOverflow + delta * itemRows;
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

    static int CardColumns(DashState state) => Grid(state).Columns;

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
        state.View = null;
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
        public int Columns;
        public int GridTop;
        public int GridLeft;
        public bool Details;
        public bool Help;
        public bool Picker;
        public bool FocusOnConfirm;
        public int Selected;
        public int SelectedSlot = 1;
        public int SelectedOverflow = -1;
        public int OverflowCount;
        public int OverflowItemRows = 1;
        public int OverflowColumns = 1;
        public bool Moving;
        public int PaneIndex;
        public string? SelectedSessionId;
        public string SlotDigits = "";
        public DateTimeOffset SlotDigitsAt;
        public Action? Invalidate;
        public int LayoutWidth = 110;
        public int LayoutHeight = 36;
        public bool FixedLayoutSize;
        public bool SplashDone = true;
        public DateTimeOffset SplashStartedAt;
        public int SplashAtMs = -1;
        public BoardView? View;
        public long ViewAt;
        public List<SessionState>? SplashLive;
        public List<DetectedPane> Panes = [];
        public int PaneMatches;
        public string Screen = "";
        public bool FreshRoot;
        public bool NoPane;
    }
}
