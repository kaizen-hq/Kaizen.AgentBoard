# Plan 018 — Card grid

**Status:** Done  
**Date:** December 20, 2026  
**Depends on:** plan-001, plan-009

Let the operator choose how many card columns the board shows. With a
fixed column count, the cards grow to fill the screen. With 0, the cards
flow as they do now.

## Today

- Each card is a fixed 34 × 6 cells (`Card` and `EmptyCard` in
  `src/Dashboard.cs`).
- A `WrapPanel` puts as many cards on a row as fit. `CardColumns` gives
  the same number for arrow keys, the splash handoff and the UI capture.
- Extra space at the right and the bottom stays empty.

## Setting

`columns` has one of these values:

| Value | Grid for 12 slots |
| --- | --- |
| `0` (auto) | Cards flow with the screen width, 34 × 7. Default. |
| `1` | 1 × 12 |
| `2` | 2 × 6 |
| `3` | 3 × 4 |
| `4` | 4 × 3 |
| `6` | 6 × 2 |
| `12` | 12 × 1 |

- The allowed values are 0 and the divisors of `BoardStore.SlotCount`,
  computed from that number, not written as a list. So every row is full
  and the grid is a balanced rectangle. If the slot count changes, the
  choices change with it.
- Rows = slot count ÷ columns.
- The value is saved in `ui.json` (`UiPrefs.Columns`), like view and
  mode. A saved value that is no longer allowed becomes 0.

## Controls

- **G** (grid) goes to the next value: 0 → 1 → 2 → 3 → 4 → 6 → 12 → 0.
  **Shift+G** goes back.
- The header shows the grid: `cards · stable · 4×3`, or `auto` for 0.
- `board --columns <n>` starts the dashboard with a value and saves it.
  An invalid value prints the allowed values and exits with code 2.
- Help and the key footer list **G**. The coach guide on `board-coach`
  must add it when that branch merges.

## Size of each card

For a fixed column count, compute the card size on each frame from the
terminal size:

```
gap     = 1 cell between cards, as now
width   = (screen width  - gap × (columns - 1)) ÷ columns
height  = (screen height - header - footer - gap × (rows - 1)) ÷ rows
width   = clamp(width,  34, 72)
height  = max(height, round(width ÷ 4.5))   shape rule, see below
height  = clamp(height,  7, 14)
```

- **Minimum 34 × 7:** one row taller than today's card (see "Task row").
- **Shape rule:** cards look too short for their width today. A
  Ghostty cell is about 2.2 times as tall as it is wide, so 34 × 6 cells
  is about 2.6 : 1 in pixels. The rule `height ≥ width ÷ 4.5` keeps a
  card at about 2 : 1 or taller. The shape rule can make the grid taller
  than the screen; then the grid scrolls (see below). Try it in Ghostty
  and change the divisor if it looks wrong.
- **Maximum 72 × 14:** one column on a wide screen must not make a card
  wider than a line of text can use. A card at the maximum width is
  centered, and the space at each side stays empty. Decision: try 72 × 14
  first and adjust after a look in Ghostty.
- Each card in the grid has the same size. The remainder of a division
  goes to the margins, not to some cards.

## Task row

Today the third line of a card (`Replay.SummaryLine`) shows only one of
these: the open question, the approval text, the latest status message,
or the task. When an agent reports a status, its task disappears from the
card.

All cards, also in auto mode, get one more row, so the minimum card is
34 × 7:

1. Client and age
2. Name
3. **Task** — what the agent is working on (`check_in` task). Empty when
   the name already says it.
4. **Now** — the question, the approval text, or the latest status or
   tool, as `SummaryLine` gives it without the task fallback.
5. State line or spinner

## Content of larger cards

A card taller than 7 rows shows more lines under the Now line, in this
order, as space allows. The state line stays at the bottom of the card.

6. Progress bar, when the session reports progress
7. The rest of a long question or approval text, wrapped
8. Project folder

Text lines use the full card width with an ellipsis, as now. A card that
is wider but not taller shows the same 4 lines with less truncation.

## When the grid does not fit

Decision (December 20, 2026): a grid never shrinks below the chosen
column count. A grid that is too big scrolls, with a scroll bar. An
automatic change of the column count would be hard to understand.

- **Too wide:** the board shows the columns that fit and a horizontal
  scroll bar under the grid.
- **Too tall:** the board shows the rows that fit and a vertical scroll
  bar at the right of the grid.
- The visible part moves only as far as needed to show the selected
  card, for arrow keys and for slot keys.
- Hex1b can scroll only to a focused widget, and a card cannot take focus
  from outside Hex1b. So the board draws the visible rows and columns
  itself and adds Hex1b scroll bars. The mouse wheel does not scroll a
  fixed grid; the keys do.
- **Auto (0)** keeps today's rule, including the one-column-less rule
  when the rows do not fit.

## Other modes

- **Missions mode:** sections keep their own wrap panels. With a fixed
  column count, each section uses the same columns and card size; a
  short last row is allowed there, because a section has any number of
  cards.
- **List view:** no change.
- **Splash:** the splash board uses the same grid and card size, so the
  handoff at the end of the scroll matches the real board. The handoff
  rule `CardColumns(state) >= 2` uses the effective column count.

## Code

- `GridLayout` record: requested columns, effective columns, rows, card
  width, card height, left margin. One function computes it from the
  state and the terminal size. `CardColumns`, the arrow keys, the
  splash and the UI capture all use it.
- `Card` and `EmptyCard` take the size as arguments instead of the fixed
  34 × 6.
- All card grids, auto included, are a `VStack` of `HStack` rows, not a
  `WrapPanel`, so each row holds exactly `columns` cards.

## Requirements and plan changes

- Plan-001, Toggles: add **G** for the card grid.
- Requirements, dashboard layout: add "The operator can choose the card
  columns: auto, or a divisor of the slot count. Cards then fill the
  screen within a minimum and maximum size."

## Tests

UI capture tests with a fixed terminal size:

- `columns = 0` at 110 × 36 gives today's flow with 34 × 7 cards.
- A card whose agent reported a task and then a status shows both.
- `columns = 4` at 200 × 50: 3 rows of 4 cards, each card wider and
  taller than 34 × 6, and all cards the same size.
- `columns = 1` at 200 × 50: each card is 72 wide and centered; the grid
  scrolls, and Down moves the selection one card and keeps it in view.
- `columns = 12` at 110 × 36: does not fit; slot 9 selected scrolls the
  grid sideways, and a horizontal scroll bar shows.
- **G** cycles through the values in order and saves each one.
- Down moves the selection by the effective column count.
- `board --columns 5` exits with code 2 and lists `0 1 2 3 4 6 12`.
- A tall card shows the progress bar and the open question.
- The splash at a fixed column count hands off with no jump.

## Results

- Grids checked in UI captures at 110 × 36 and 200 × 50: auto (5
  columns of 34 × 7 at 200 wide), 4×3 (cards 49 × 14), 1×12 (cards
  72 × 14, centered, vertical scroll), and 12×1 (horizontal scroll).
- 6 new tests; 45 tests pass.
- Capture options for tests: `BOARD_UI_COLUMNS`, `BOARD_UI_GRID_KEYS`,
  `BOARD_UI_SELECT`, and `BOARD_UI_DOWN=<count>`.

## Done when

- The operator can choose each grid on this Mac in Ghostty, and the
  cards fill the window up to the maximum size.
- `columns = 0` flows as before, with the 7-row card.
- All tests pass, and the Native AOT executable runs them.

## Decisions

- Maximum card 72 × 14: try it, then adjust in Ghostty. It can become a
  setting later.
- **G** offers only balanced grids. No grid with a short row, for
  example 5 columns.
- Cards get taller: the task row and the shape rule.
