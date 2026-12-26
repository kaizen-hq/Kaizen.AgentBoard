# ADR-0039: A subagent starts in the list

**Status:** Accepted  
**Date:** 2026-12-26

## Context

A live subagent took one of the twelve card slots. **J**, Space and
**L** do nothing on that card, because the subagent runs in its
parent's pane. Several subagents could push another agent into the
list. Plan 023 recorded list-only display as one alternative. The
operator chose that start, and asked that a subagent can still move
to the board.

## Decision

- A new subagent starts in the list and takes no slot.
- The operator can place it with **P** or a slot key.
- A later report keeps a placed subagent in its slot.
- A later report leaves an unplaced subagent in the list.
- `board defrag` packs a placed subagent. It leaves an unplaced
  subagent in the list.

## Consequences

- Twelve slots stay available for agents the operator can jump to.
- A blocked subagent is in the list until the operator places it.

## Sources

- operator request, December 26, 2026
- [plan-023](../plans/plan-023-subagent-slots.md)
- [ADR-0029](0029-subagents-have-no-pane.md)
