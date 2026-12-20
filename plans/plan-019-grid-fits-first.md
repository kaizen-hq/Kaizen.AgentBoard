# Plan 019 — Grid fits first

**Status:** Done  
**Date:** December 20, 2026  
**Depends on:** plan-018

A requested card grid fits the window whenever its cards can be at least
12 × 3. It scrolls only below that size. See ADR-0027.

## Change

- `Grid` in `src/Dashboard.cs`: card width = usable ÷ columns − 1, card
  height = available ÷ rows − 1, clamped to 12–72 and 3–14. The shape
  rule is gone.
- `CardTitle`: drop the slot key hint, then the state word, when the card
  is too narrow for them.
- `Card`: with fewer than 5 inner lines, show name, state, now, then
  client and age, in that order of importance.
- `EmptyCard`: the dot stays inside a 3-row card.

## Tests

- 4 columns at 123 × 40: 4 × 3 with cards narrower than 34, all the same
  size, and no scroll bar.
- 6 columns at 160 × 14: all 12 cards show, with name and state, and no
  scroll bar.
- 12 columns at 160 × 30: 12 × 1 with no scroll bar, titles with the
  slot and the symbol only.
- The 1-column test uses 200 × 36, where 12 rows of 3 do not fit, so the
  grid still scrolls.

## Results

- 46 tests pass. The 12-column wide test still scrolls at 110 columns.
