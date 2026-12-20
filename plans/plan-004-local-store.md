# Plan 004 — Local store

**Status:** Done  
**Date:** December 19, 2026  
**Depends on:** plan-003

Persist events, slots, and terminal locations on the local machine. Board
rebuilds the current view from this store on startup. Reports are accepted
whether the dashboard is open or closed.

> The event file layout changed in [plan-016](plan-016-ndjson-event-store.md):
> one NDJSON file for each session.

## Requirements covered

- Section 1: no central service, network listener, account, or remote repo
- Section 6: store layout, `BOARD_HOME`, atomic writes, replay, sanitization

## Store

Default location: the user's local application data directory.

`BOARD_HOME`, when set to an absolute path, selects an isolated store shared
by participating processes.

Keep three concerns separate:

- events
- slot assignments
- terminal locations

On Unix, newly created store files and directories are owner-only.

## Writes and replay

- Publish complete event files atomically
- Replay by timestamp, then event ID
- Deduplicate within a session
- Skip malformed stored reports with a diagnostic and continue
- Reports persist until the user removes them

## Privacy

- Sanitize display text
- Never read terminal contents or conversation transcripts
- Live titles and inferred conversation names stay in memory
- Never copy those names into events, saved bindings, or shell snapshots
- The store is private to one OS user; same-user processes can still read it

## Done when

- Two processes can emit concurrently into one store
- Restarting Board rebuilds the same sessions and slots
- A malformed event file does not hide valid sessions
- `BOARD_HOME` isolates a test store from the default store
