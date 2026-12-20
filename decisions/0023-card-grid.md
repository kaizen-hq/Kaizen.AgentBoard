# ADR-0023: Balanced card grids that fill the screen and scroll, never shrink

**Status:** Accepted; card size superseded by [ADR-0027](0027-grid-fits-first.md)  
**Date:** 2026-12-20

## Context

Cards were a fixed 34 × 6 and left the rest of the screen empty. They
looked too short for their width, and the task disappeared when an agent
reported a status.

## Decision

- **G** and Shift+G, or `board --columns <n>`, choose 0 (auto) or a
  divisor of the slot count: 1, 2, 3, 4, 6, 12. No grid with a short
  row.
- A fixed grid sizes equal cards between 34 × 7 and 72 × 14, with height
  at least width ÷ 4.5. A card at the maximum width is centered.
- A grid too big for the window scrolls with a scroll bar and follows
  the selection. It never reduces the column count by itself.
- Every card has a task row and a "now" row.

## Consequences

- The mouse wheel does not scroll a fixed grid, because Hex1b keeps
  focus control internal; Board draws the visible window itself.
- The maximum size can become a setting after use.

## Sources

- [plans/plan-018-card-grid.md](../plans/plan-018-card-grid.md)
- commit `d87faa8`
