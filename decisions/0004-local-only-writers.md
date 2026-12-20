# ADR-0004: Local only: each Board process writes its own reports

**Status:** Accepted  
**Date:** 2026-12-19

## Context

Requirements section 1: accept reports whether the dashboard is open or
closed. No central service, network listener, account or remote
repository.

## Decision

- No daemon. The writers are the processes that the clients start:
  `board hook <client>` (one process for each hook event), `board mcp`
  (one stdio server for each agent session) and `board emit`.
- The dashboard only reads the store.
- Writers coordinate through the file system only (see ADR-0019).

## Consequences

- Reports are kept while the dashboard is closed.
- Concurrency control must work between unrelated processes.
- Routing writes through the dashboard was rejected: events would be
  lost while it is closed, and it would need a local listener.

## Sources

- [requirements.md](../requirements.md) §1
- [plans/plan-004-local-store.md](../plans/plan-004-local-store.md)
- [plans/plan-016-ndjson-event-store.md](../plans/plan-016-ndjson-event-store.md)
