# ADR-0038: STALE after thirty quiet minutes; X unslots; memory agents stay off the slots

**Status:** Accepted  
**Date:** 2026-12-22

## Context

Codex memory threads named `memories_v2` took card slots and stayed
WORKING, often with `Running Bash`, after the tool had finished. Other
agents can also stay WORKING when a turn never ends. The operator asked
for memory agents in the list, a way to free a slot, and a quiet state
that is not IDLE.

## Decision

- After 30 minutes without a report, a WORKING session shows STALE in a
  dimmer gray than IDLE. New activity shows WORKING again.
- BLOCKED, QUESTION, and APPROVAL stay visible while the session is quiet.
- `tool.finished` clears the matching `Running` message.
- A Codex memory agent stays in the list and takes no slot. The match is
  a Codex session with a `memories_v2` or `memory_v2` label, or a working
  folder with that name. The same label on another client is ordinary
  work.
- A session on the list, with no report for one hour and with no open
  question or approval, leaves the live board and the list. A later
  report returns a memory agent to the list. Any other session takes
  the first free slot. A session that still holds a slot stays.
- **X** removes the selected session from its slot. The next hook or
  report gives it the first free slot.

## Consequences

- Twelve slots stay available for the agents the operator is watching.
- A quiet card no longer looks busy.

## Sources

- operator request, December 22, 2026
- operator request, December 26, 2026: limit the memory-agent match to Codex
- [requirements.md](../requirements.md) §3
