# ADR-0006: Opaque session IDs; MCP reports bind to the calling client session

**Status:** Accepted  
**Date:** 2026-12-19

## Context

Several agents can share a folder, a project name or a terminal title.
Grok's MCP calls first made a separate card from its hook events.

## Decision

- A session is identified only by its opaque session ID. Never merge
  sessions because of a shared project, label, title or MCP connection.
- `board mcp` binds a report to the calling client session when the
  client supplies it (Codex thread metadata, Claude session ID, Grok
  session metadata, or Grok's hook receipt for the tool call).
- A subagent is its own session with a parent reference.

## Consequences

- One Grok conversation stays on one card.
- Unmatched MCP calls can appear as a separate session.

## Sources

- commit `3406622`
- commit `6426633`
- [plans/plan-005-sessions-and-attention.md](../plans/plan-005-sessions-and-attention.md)
- [plans/plan-007-mcp.md](../plans/plan-007-mcp.md)
