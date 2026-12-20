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
    const int HandoffHoldMs = 2500;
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
        if (state.SplashStartedAt == default)
            state.SplashStartedAt = DateTimeOffset.UtcNow;
        var ms = state.SplashAtMs >= 0
            ? state.SplashAtMs
            : (DateTimeOffset.UtcNow - state.SplashStartedAt).TotalMilliseconds;

        var live = Replay.Live(Replay.Build(store).Sessions);
        var agents = live
            .OrderBy(s => s.Slot is >= 1 and <= BoardStore.SlotCount ? s.Slot : int.MaxValue)
            .ThenBy(Replay.DisplayName)
            .ToList();
        var handoff = SplashHandoff(state, agents);
        var rowsEndMs = RowsMs + Math.Max(1, agents.Count) * RowStepMs;
        var handoffMs = Math.Max(FoundMs, rowsEndMs) + RosterHoldMs;
        var endMs = handoff
            ? handoffMs + Math.Max(0, SlottedCount(agents) - 1) * CardStepMs + HandoffHoldMs
            : Math.Max(FoundMs, rowsEndMs) + ListHoldMs;

        if (state.SplashAtMs < 0 && ms >= endMs)
        {
            state.SplashDone = true;
            return null;
        }

        var screen = handoff && ms >= handoffMs
            ? SplashBoard(ctx, live, agents, state, ms - handoffMs)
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
                var children = new List<Hex1bWidget> { HelpLogo(v, state), v.Text("") };

                // Type the title one letter at a time; a space costs one step like a letter.
                const string plain = "AGENT BOARD";
                var letters = Math.Clamp((int)Math.Floor((ms - TitleStartMs) / LetterMs) + 1, 0, plain.Length);
                if (wide)
                {
                    var columns = TitleColumns(plain[..letters]);
                    foreach (var row in BlockTitle)
                        children.Add(Colored(v, "  " + row[..columns].PadRight(row.Length), Hex1bColor.White));
                }
                else
                {
                    children.Add(Colored(v, "  " + plain[..letters], Hex1bColor.White));
                }

                children.Add(v.Text(""));
                for (var i = 0; i < SelfTest.Length; i++)
                {
                    var shown = ms >= SelfTestMs + i * SelfTestStepMs;
                    children.Add(Colored(v, shown ? "  " + SelfTest[i] : "", Hex1bColor.Green));
                }

                children.Add(v.Text(""));
                if (ms >= FoundMs)
                {
                    children.Add(Colored(v, agents.Count == 0
                        ? "  NO AGENTS FOUND"
                        : $"  FOUND {agents.Count} {(agents.Count == 1 ? "AGENT" : "AGENTS")}", Hex1bColor.Yellow));
                    if (agents.Count == 0)
                        children.Add(Colored(v, "  Connect a client: board setup grok", Hex1bColor.Gray));
                }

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

    // The handoff: the header comes in and each agent snaps into its real card, in score order.
    static Hex1bWidget SplashBoard(RootContext ctx, List<SessionState> live, List<SessionState> agents, DashState state, double ms)
    {
        var shown = 1 + (int)(ms / CardStepMs);
        var slotted = agents.Where(s => s.Slot is >= 1 and <= BoardStore.SlotCount).ToList();
        var need = live.Count(s => Replay.Section(s) == "Needs You");
        var working = live.Count(s => Replay.PrimaryLabel(s) == "WORKING");
        var ready = live.Count(s => Replay.PrimaryLabel(s) == "READY");

        return ctx.VStack(v =>
        [
            HeaderBar(v, need, working, ready, state),
            v.VScrollPanel(v.WrapPanel(w => Enumerable.Range(1, BoardStore.SlotCount).Select(slot =>
            {
                var rank = slotted.FindIndex(s => s.Slot == slot);
                Hex1bWidget card = rank >= 0 && rank < shown
                    ? Card(w, slotted[rank], false)
                    : ms >= EmptyDelayMs && rank < 0
                        ? EmptyCard(w, slot, false)
                        : w.Text("").FixedWidth(34).FixedHeight(6);
                return w.Padding(0, 1, 0, 1, card);
            }).ToArray())).FillHeight(),
            Colored(v, "  PRESS ANY KEY", Hex1bColor.Yellow)
        ]);
    }

    static Hex1bWidget Colored<TParent>(WidgetContext<TParent> ctx, string text, Hex1bColor color)
        where TParent : Hex1bWidget =>
        ctx.ThemePanel(theme => theme.Set(GlobalTheme.ForegroundColor, color), ctx.Text(text).Ellipsis());

    static void BindSplash(InputBindingsBuilder b, DashState state)
    {
        void Skip()
        {
            state.SplashDone = true;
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
