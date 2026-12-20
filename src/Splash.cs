using Hex1b;
using Hex1b.Input;
using Hex1b.Theming;
using Hex1b.Widgets;

// The start splash: logo and title, a self test, the agents it found as high-score lines,
// then each line becomes its card in the real slot grid, so the splash hands off to the board.
internal static partial class Dashboard
{
    const int TitleStartMs = 200;
    const int LetterMs = 110;
    const int PressKeyMs = 900;
    const int SelfTestMs = 1200;
    const int SelfTestStepMs = 300;
    const int FoundMs = 2400;
    const int RowsMs = 2800;
    const int RowStepMs = 400;
    const int RosterHoldMs = 2500;
    const int CardStepMs = 350;
    const int EmptyDelayMs = 250;
    const int MorphHoldMs = 1200;
    const int ScrollRowMs = 70;
    const int ScrolledHoldMs = 300;
    const int ListHoldMs = 3000;

    static readonly string[] SelfTest =
    [
        "SELF TEST   MEMORY ...... OK",
        "            HOOKS ....... OK",
        "            STORE ....... OK"
    ];

    static readonly Dictionary<char, string[]> BlockFont = new()
    {
        ['A'] = [" ███ ", "█   █", "█████", "█   █", "█   █"],
        ['G'] = [" ████", "█    ", "█  ██", "█   █", " ████"],
        ['E'] = ["█████", "█    ", "████ ", "█    ", "█████"],
        ['N'] = ["█   █", "██  █", "█ █ █", "█  ██", "█   █"],
        ['T'] = ["█████", "  █  ", "  █  ", "  █  ", "  █  "],
        ['B'] = ["████ ", "█   █", "████ ", "█   █", "████ "],
        ['O'] = [" ███ ", "█   █", "█   █", "█   █", " ███ "],
        ['R'] = ["████ ", "█   █", "████ ", "█  █ ", "█   █"],
        ['D'] = ["████ ", "█   █", "█   █", "█   █", "████ "],
        [' '] = ["  ", "  ", "  ", "  ", "  "]
    };

    static readonly string[] BlockTitle = Enumerable.Range(0, 5)
        .Select(row => string.Join(" ", "AGENT BOARD".Select(c => BlockFont[c][row])))
        .ToArray();

    // Returns null when the splash has finished; the caller then draws the board.
    static Hex1bWidget? BuildSplash(RootContext ctx, BoardStore store, DashState state)
    {
        // Replaying the store takes most of a second on a large board, so read it once and keep it;
        // replaying on every frame left the title typing a word at a time and the scroll jerky.
        state.SplashLive ??= Replay.Live(Replay.Build(store).Sessions);
        var live = state.SplashLive;
        if (state.SplashStartedAt == default)
            state.SplashStartedAt = DateTimeOffset.UtcNow;
        var ms = state.SplashAtMs >= 0
            ? state.SplashAtMs
            : (DateTimeOffset.UtcNow - state.SplashStartedAt).TotalMilliseconds;

        var agents = live
            .OrderBy(s => s.Slot is >= 1 and <= BoardStore.SlotCount ? s.Slot : int.MaxValue)
            .ThenBy(Replay.DisplayName)
            .ToList();
        var handoff = SplashHandoff(state, agents);
        var rowsEndMs = RowsMs + Math.Max(1, agents.Count) * RowStepMs;
        var handoffMs = Math.Max(FoundMs, rowsEndMs) + RosterHoldMs;
        var scrollMs = handoffMs + SlottedCount(agents) * CardStepMs + MorphHoldMs;
        var endMs = handoff
            ? scrollMs + SplashTopRows(state, agents) * ScrollRowMs + ScrolledHoldMs
            : Math.Max(FoundMs, rowsEndMs) + ListHoldMs;

        if (state.SplashAtMs < 0 && ms >= endMs)
        {
            EndSplash(state);
            return null;
        }

        var screen = handoff && ms >= handoffMs
            ? SplashBoard(ctx, live, agents, state, ms - handoffMs, (int)Math.Clamp((ms - scrollMs) / ScrollRowMs, 0, SplashTopRows(state, agents)))
            : SplashBoot(ctx, agents, state, ms);
        return screen.RedrawAfter(60).InputBindings(b => BindSplash(b, state));
    }

    // Cards only appear in the handoff when the board itself would draw stable cards in a grid.
    static bool SplashHandoff(DashState state, List<SessionState> agents) =>
        state.Cards && state.Stable && CardColumns(state) >= 2 && SlottedCount(agents) > 0;

    static int SlottedCount(List<SessionState> agents) =>
        agents.Count(s => s.Slot is >= 1 and <= BoardStore.SlotCount);

    static Hex1bWidget SplashBoot(RootContext ctx, List<SessionState> agents, DashState state, double ms)
    {
        var width = state.LayoutWidth > 0 ? state.LayoutWidth : 110;
        var wide = width >= BlockTitle[0].Length + 4;
        return ctx.ThemePanel(
            theme => theme
                .Set(GlobalTheme.ForegroundColor, Hex1bColor.White)
                .Set(GlobalTheme.BackgroundColor, Hex1bColor.Black),
            ctx.VStack(v =>
            {
                var children = SplashTop(v, agents, state, ms).Select(t => t.Widget).ToList();
                var fixedRows = children.Count + 3;
                var room = Math.Max(1, (state.LayoutHeight > 0 ? state.LayoutHeight : 36) - fixedRows);
                var visible = agents.Count > room ? room - 1 : agents.Count;
                for (var i = 0; i < visible; i++)
                {
                    if (ms < RowsMs + i * RowStepMs)
                        break;
                    var session = agents[i];
                    var label = Replay.PrimaryLabel(session);
                    children.Add(Colored(v, ScoreLine(session, label, wide), StateColor(label)));
                }

                if (visible < agents.Count && ms >= RowsMs + visible * RowStepMs)
                    children.Add(Colored(v, $"  +{agents.Count - visible} MORE", Hex1bColor.Gray));

                children.Add(v.Text(""));
                if (ms >= PressKeyMs)
                {
                    var on = ((int)((ms - PressKeyMs) / 450) % 2) == 0;
                    children.Add(Colored(v, "  PRESS ANY KEY", on ? Hex1bColor.Yellow : Hex1bColor.DarkGray));
                }

                return children.ToArray();
            }));
    }

    // The part above the roster: logo, title, self test and the FOUND line, with the rows each one takes.
    static List<(Hex1bWidget Widget, int Rows)> SplashTop<TParent>(WidgetContext<TParent> v, List<SessionState> agents, DashState state, double ms, bool logoAsRows = false)
        where TParent : Hex1bWidget
    {
        var wide = SplashWide(state);
        // Once the scroll starts the logo image gives way to four blank rows that scroll off one by one.
        // Dropping the image while other rows move into its cells left those cells blank in Ghostty.
        var top = new List<(Hex1bWidget, int)>();
        if (logoAsRows)
            top.AddRange(Enumerable.Range(0, 4).Select(_ => ((Hex1bWidget)v.Text(""), 1)));
        else
            top.Add((HelpLogo(v, state), 4));
        top.Add((v.Text(""), 1));

        // Type the title one letter at a time; a space costs one step like a letter.
        const string plain = "AGENT BOARD";
        var letters = Math.Clamp((int)Math.Floor((ms - TitleStartMs) / LetterMs) + 1, 0, plain.Length);
        if (wide)
        {
            var columns = TitleColumns(plain[..letters]);
            foreach (var row in BlockTitle)
                top.Add((Colored(v, "  " + row[..columns].PadRight(row.Length), Hex1bColor.White), 1));
        }
        else
        {
            top.Add((Colored(v, "  " + plain[..letters], Hex1bColor.White), 1));
        }

        top.Add((v.Text(""), 1));
        for (var i = 0; i < SelfTest.Length; i++)
        {
            var shown = ms >= SelfTestMs + i * SelfTestStepMs;
            top.Add((Colored(v, shown ? "  " + SelfTest[i] : "", Hex1bColor.Green), 1));
        }

        top.Add((v.Text(""), 1));
        if (ms >= FoundMs)
        {
            top.Add((Colored(v, agents.Count == 0
                ? "  NO AGENTS FOUND"
                : $"  FOUND {agents.Count} {(agents.Count == 1 ? "AGENT" : "AGENTS")}", Hex1bColor.Yellow), 1));
            if (agents.Count == 0)
                top.Add((Colored(v, "  Connect a client: board setup grok", Hex1bColor.Gray), 1));
        }

        return top;
    }

    static bool SplashWide(DashState state) =>
        (state.LayoutWidth > 0 ? state.LayoutWidth : 110) >= BlockTitle[0].Length + 4;

    // Rows above the board once the roster has turned into cards: logo 4, gap, title, gap, self test 3, gap, FOUND.
    static int SplashTopRows(DashState state, List<SessionState> agents) =>
        4 + 1 + (SplashWide(state) ? BlockTitle.Length : 1) + 1 + SelfTest.Length + 1 + (agents.Count == 0 ? 2 : 1);

    // Width in block columns of the first letters, with the one-column gap after each.
    static int TitleColumns(string typed) =>
        typed.Length == 0 ? 0 : Math.Min(BlockTitle[0].Length, typed.Sum(c => BlockFont[c][0].Length + 1));

    static string ScoreLine(SessionState session, string label, bool wide)
    {
        var slot = session.Slot is >= 1 and <= BoardStore.SlotCount ? $"{session.Slot}." : "-";
        var name = Replay.DisplayName(session).ToUpperInvariant();
        var client = (session.Client ?? "-").ToUpperInvariant();
        if (!wide)
            return $"  {slot,-3} {name} {label}";
        if (name.Length > 22)
            name = name[..21] + "…";
        return $"  {slot,-4} {name} {new string('.', 24 - name.Length)} {client,-8} {label}";
    }

    // The handoff: each roster line turns into its card where the list was, in score order,
    // then the whole splash scrolls up a row at a time until the header is at the top,
    // which is exactly the normal board.
    static Hex1bWidget SplashBoard(RootContext ctx, List<SessionState> live, List<SessionState> agents, DashState state, double ms, int scrolled)
    {
        var shown = 1 + (int)(ms / CardStepMs);
        var slotted = agents.Where(s => s.Slot is >= 1 and <= BoardStore.SlotCount).ToList();
        // From the first scrolled row, mark the slot the board will select, so the last frame is the board.
        var selected = scrolled > 0 ? (state.SelectedSlot is >= 1 and <= BoardStore.SlotCount ? state.SelectedSlot : 1) : 0;

        return ctx.VStack(v =>
        {
            var children = new List<Hex1bWidget>();
            var dropped = 0;
            foreach (var (widget, rows) in SplashTop(v, agents, state, 1_000_000, logoAsRows: scrolled > 0))
            {
                if (dropped + rows <= scrolled)
                {
                    dropped += rows;
                    continue;
                }

                children.Add(widget);
            }

            // The header bar waits for the cards to reach the top; until then a blank row keeps its place.
            children.Add(v.Text(""));
            // A plain grid, not a scroll panel: the board's own scroll panel must not inherit the
            // tiny height this one has while the splash still fills the screen.
            var grid = Grid(state);
            children.Add(CardGrid(v, grid, BoardStore.SlotCount, (w, i, size) =>
            {
                var slot = i + 1;
                var rank = slotted.FindIndex(s => s.Slot == slot);
                return rank >= 0 && rank < shown
                    ? Card(w, slotted[rank], slot == selected, size)
                    : ms >= EmptyDelayMs && rank < 0
                        ? EmptyCard(w, slot, slot == selected, size)
                        : w.Text("").FixedWidth(size.Width).FixedHeight(size.Height);
            }, state.GridTop, state.GridLeft).FillHeight());
            children.Add(Colored(v, "  PRESS ANY KEY", Hex1bColor.Yellow));
            return children.ToArray();
        });
    }

    static void EndSplash(DashState state) => state.SplashDone = true;

    static Hex1bWidget Colored<TParent>(WidgetContext<TParent> ctx, string text, Hex1bColor color)
        where TParent : Hex1bWidget =>
        ctx.ThemePanel(theme => theme.Set(GlobalTheme.ForegroundColor, color), ctx.Text(text).Ellipsis());

    static void BindSplash(InputBindingsBuilder b, DashState state)
    {
        void Skip()
        {
            EndSplash(state);
            state.Invalidate?.Invoke();
        }

        b.AnyCharacter().Action(_ => Skip(), "Skip");
        foreach (var key in new[]
                 {
                     Hex1bKey.Enter, Hex1bKey.Spacebar, Hex1bKey.Escape, Hex1bKey.Tab, Hex1bKey.Backspace,
                     Hex1bKey.UpArrow, Hex1bKey.DownArrow, Hex1bKey.LeftArrow, Hex1bKey.RightArrow, Hex1bKey.F1
                 })
            b.Key(key).Global().Action(Skip, "Skip");
        BindLetter(b, Hex1bKey.Q, Skip, "Skip");
    }
}
