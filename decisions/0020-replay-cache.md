# ADR-0020: Read only new lines, and replay at most every 250 ms

**Status:** Accepted  
**Date:** 2026-12-20

## Context

A spinner makes the dashboard draw about 27 frames each second, and
each frame replayed the whole store. Main used a full CPU core.

## Decision

- The store keeps the parsed events of each file and reads only the
  bytes after its last offset.
- The dashboard replays at most every 250 ms, and at once after a link,
  an unlink or a slot move.

## Consequences

- The dashboard uses about 18% of a core with a spinner on screen.
- A state change can show up to 250 ms late.

## Sources

- commit `cf3b692`
- [plans/plan-016-ndjson-event-store.md](../plans/plan-016-ndjson-event-store.md)
