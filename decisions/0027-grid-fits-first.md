# ADR-0027: A requested grid fits the window before it scrolls

**Status:** Accepted  
**Date:** 2026-12-20  
**Supersedes:** ADR-0023 (card size only)

## Context

ADR-0023 kept fixed-grid cards at 34 × 7 or larger, and made a card at
least as tall as its width ÷ 4.5. So a requested grid scrolled even when
smaller cards would fit, for example 4 columns in one pane of a split
Ghostty window (about 123 columns). The operator wants the requested
grid whenever the cards can fit.

## Decision

- A fixed grid sizes its cards from the window: width = usable width ÷
  columns, height = available height ÷ rows, each less the one-cell gap.
- Limits: at most 72 × 14; at least 12 × 3. 3 rows hold the name.
- A narrow card shortens its title in steps: ` ▸ 10 [0]  ! APPROVAL `,
  then ` ▸ 10  ! APPROVAL `, then ` ▸ 10 ! `. The state symbol (`!`,
  `●`, `✓`, `·`), the color and the heavy border still show the state.
  12 columns hold the shortest title and a few letters of the name.
- The grid scrolls only when its cards would be smaller than 12 × 3.
- No shape rule.
- A short card keeps lines in this order: name, state, now, client and
  age, task. Cards of 7 rows or more show the full layout and extra lines
  as before.
- Auto (0) does not change: 34 × 7 cards flow with the width.
- The rest of ADR-0023 stays: balanced grids only, **G** and
  `board --columns`, scroll bars that follow the selection.

## Consequences

- Small windows show the whole requested grid with less text on each
  card.
- Cards can be wider than 2 : 1 again on short, wide windows.
- With the symbol only, the four Needs You states share `!`, and IDLE
  shares `·` with EMPTY. Color and the card content tell them apart.

## Sources

- [plans/plan-019-grid-fits-first.md](../plans/plan-019-grid-fits-first.md)
- [ADR-0023](0023-card-grid.md)
