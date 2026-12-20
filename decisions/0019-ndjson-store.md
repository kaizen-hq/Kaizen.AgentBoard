# ADR-0019: One NDJSON file for each session, with a locked append

**Status:** Accepted  
**Date:** 2026-12-20

## Context

One JSON file for each event gave 14,211 files and 56 MB on disk for
8 MB of data, and a replay took most of a second. The dashboard replayed
each second. Options: compaction, JSON-LD, ZoneTree.Sql, SQLite, NDJSON.

## Decision

- Store each session's events in `events/<session>.ndjson`, one event on
  each line. The operator prefers NDJSON over JSON Lines.
- Each append holds an exclusive lock (`FileShare.None`, which is
  `flock` on Unix) and retries for up to 2 s.
- If the last line has no line end, add one before the append. The
  reader skips a bad or incomplete line with a diagnostic.
- No migration: the new store started empty, and the old folders were
  deleted.
- Rejected: JSON-LD (larger, no faster), ZoneTree.Sql (young, needs a
  server for several writers). Deferred: SQLite in WAL mode, if Board
  needs queries across sessions or months of history.

## Consequences

- 40 files and 6.7 MB for the same events. `board list` takes 0.25 s.
- A test without the lock lost 2–4 of 300 parallel events, so the lock
  is necessary.
- Only processes of one session share a file, so sessions never block
  each other.

## Sources

- [plans/plan-016-ndjson-event-store.md](../plans/plan-016-ndjson-event-store.md)
- commit `cf3b692`
- [requirements.md](../requirements.md) §6
