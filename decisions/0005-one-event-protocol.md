# ADR-0005: One versioned event protocol for scripts, hooks and MCP

**Status:** Accepted  
**Date:** 2026-12-19

## Context

Three entry points report the same facts: scripts, client hooks and
MCP tools. They need one contract.

## Decision

- Protocol v1 (`docs/protocol.md`): each event has `v`, `sessionId`,
  `eventId`, `at`, `via`, `kind` and `data`.
- `board emit` fills a missing version, event ID, time and source.
- Reject an unsupported version or event type before a write.
- A retry with the same session and event ID counts once.

## Consequences

- Hook events and MCP tool calls are translated into the same kinds.
- Deduplication by event ID within a session makes retries safe.

## Sources

- [plans/plan-003-reporting-protocol.md](../plans/plan-003-reporting-protocol.md)
- [docs/protocol.md](../docs/protocol.md)
