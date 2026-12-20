# ADR-0024: Prune removes events only when the operator asks

**Status:** Proposed  
**Date:** 2026-12-20

## Context

Reports persist until the user removes them. The store grows with ended
sessions and tool events.

## Decision

- `board prune` removes ended sessions, or one named session, with
  their slot, location and aliases. It asks before it deletes unless
  `--yes`. It never removes a live session unless the operator names it.
- No automatic prune.
- Keeping reports but dropping old tool events needs a later decision,
  maybe a separate file for hook tool events.

## Consequences

- The operator controls retention.

## Sources

- [plans/plan-017-board-prune.md](../plans/plan-017-board-prune.md)
