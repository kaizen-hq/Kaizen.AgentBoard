# ADR-0012: Jump focuses an existing pane and never types into it

**Status:** Accepted  
**Date:** 2026-12-19

## Context

The operator returns to an agent's terminal to answer. A wrong focus
could make the operator type into the wrong agent.

## Decision

- Jump (**J**, Space, a click, or `board jump <slot>`) only focuses a
  pane. Board never types, approves or answers.
- Recheck the destination at jump time. If Board cannot verify one
  pane, **J** opens a pane picker.
- **L** links the selected session to a pane and keeps focus on Board.
- `board discover` was removed; **L** and **J** rescan when needed.

## Consequences

- Some jumps need one manual choice in the picker.
- A saved link that no longer matches its pane is ignored.

## Sources

- commit `4ffc299`
- commit `a7b300b`
- commit `34e7106`
- commit `1b356da`
- [plans/plan-010-ghostty-navigation.md](../plans/plan-010-ghostty-navigation.md)
