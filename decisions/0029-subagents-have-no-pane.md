# ADR-0029: A subagent card shows its parent, and J and L do nothing on it

**Status:** Accepted  
**Date:** 2026-12-20

## Context

A Codex subagent appeared as a card named after its project, for example
"agent-build". The operator could not tell that it was a subagent. **J**
on it opened the pane picker, because a subagent runs inside its
parent's terminal and no pane title matches it. An empty slot also
showed **J** as if it could jump.

Codex hooks carry `agent_id`, `agent_type` and the parent's session ID
for subagent events, so Board knows the parent.

## Decision

- A subagent card shows `↳` before its name, and the line
  `sub of <parent> · slot <n>` in place of the task. The list view adds
  the same text after the name.
- A subagent without a name uses its agent type, for example
  `explorer`. If there is no agent type, it uses `subagent`.
- On a subagent or an empty slot, **J**, Space and **L** do nothing. The
  footer shows `[J] jump` and `[L] link` in dark gray while that card is
  selected.
- `board jump <slot>` does not change.

## Consequences

- The operator jumps to the parent card to reach a subagent's terminal.
- A Claude subagent gets the same marking when its events carry a parent.

## Sources

- [ADR-0021](0021-subagents-end.md)
