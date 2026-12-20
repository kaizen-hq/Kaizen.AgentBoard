# ADR-0011: Cards in stable mode by default; no Needs You strip

**Status:** Accepted  
**Date:** 2026-12-19

## Context

The board has two independent toggles: cards or list (**V**), and
stable or missions (**M**). An early design had a Needs You strip above
the cards.

## Decision

- First launch is cards + stable. The board remembers the toggles in
  `ui.json`.
- Stable mode leaves each card in its slot. The card itself shows the
  state, so no Needs You strip.
- The **N** key that cycled Needs You sessions was removed with the
  strip.

## Consequences

- In stable mode, an agent that needs you does not move. Its color and
  heavy border show it.
- `requirements.md` still names **N** and the Needs You section; that
  text needs a review.

## Sources

- [plans/plan-001-dashboard-layout.md](../plans/plan-001-dashboard-layout.md)
- commit `f3642d4`
- commit `94e7955`
- commit `3280ae0`
- commit `127a26d`
