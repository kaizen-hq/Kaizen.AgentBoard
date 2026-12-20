# ADR-0022: A placed slot survives while its session has no stored events

**Status:** Accepted  
**Date:** 2026-12-20

## Context

When the store was wiped, the slot clean-up released every slot, and
the operator lost the placement of Grok in slot 1.

## Decision

- The slot clean-up releases a slot only when its session has ended.
  A session with no stored events keeps its slot.
- `board defrag` and `board prune` still release such slots.

## Consequences

- A slot can stay reserved for a session whose files were deleted by
  hand, until a defrag.

## Sources

- commit `0c11976`
- [plans/plan-017-board-prune.md](../plans/plan-017-board-prune.md)
