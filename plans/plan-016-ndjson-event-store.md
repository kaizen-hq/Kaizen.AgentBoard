# Plan 016 — NDJSON event store

**Status:** Draft  
**Date:** December 20, 2026  
**Depends on:** plan-004, plan-009

Keep the events of each session in one NDJSON file. Append each event as
one locked line. Move old event files into these files when the dashboard
starts. Read only new lines on each refresh.

## Problem

Today each event is one JSON file: `events/<session>/<event>.json`.

- The store on this Mac has 14,211 event files in 45 session folders.
  They hold about 8 MB of JSON. Each small file takes a 4 KB disk block,
  so the store takes 56 MB on disk.
- About 95% of the events are `tool.started` and `tool.finished`.
- Every replay opens every file. One replay takes most of a second. The
  dashboard replays each second, and the splash replayed on each frame
  until it read the store once.
- Nothing removes events, although the requirements say that reports
  persist "until the user removes them".

## Layout

```
events/<session>.ndjson     one line for each event of the session
events/<session>/           old layout: migrated, then removed
```

- Format: NDJSON (https://ndjson.com). UTF-8, one complete JSON event on
  each line, each line ends with `\n`. Extension `.ndjson`.
- Each line is the same JSON as one event file today, with no spaces.
- `<session>` is the same safe name that `SafeFile` makes today.

## Writers

Agents write events themselves. The dashboard only reads.

| Path | Process |
| --- | --- |
| `board hook <client>` | one short process for each hook event |
| `board mcp` | one stdio server for each agent session, started by the client |
| `board emit` | one short process for each command |

No central process exists. Requirements section 1 forbids a central
service and a network listener, and reports must be accepted while the
dashboard is closed. So the writers serialize among themselves with a
file lock.

With one file for each session, only the processes of one session write
to the same file: its hooks and its own `board mcp`. Sessions never block
each other.

## Append

1. Serialize the event to one line and add `\n`.
2. Open `events/<session>.ndjson` for writing, and create it with owner-only
   permissions if it is missing.
3. Take an exclusive lock on the file (`flock`, through `FileShare.None`
   or a direct call). If the file is busy, retry for up to 2 seconds with
   short waits.
4. If the file does not end with `\n` (an earlier writer crashed during
   a write), write `\n` first.
5. Seek to the end and write the whole line with one write call.
6. Flush and release the lock.

Why a lock and not only `O_APPEND`:

- POSIX makes each `O_APPEND` write go to the end of the file, but does
  not promise that the bytes of one write stay together in a regular
  file. The `PIPE_BUF` promise is only for pipes and FIFOs.
- A write can be short (signal, full disk, quota).
- `O_APPEND` is not reliable on network file systems.
- .NET `FileStream` may write at an offset that it tracks itself and not
  with `O_APPEND`, and its buffer can split a long line. Test this; do not
  depend on it.

Deduplication stays: the reader keeps the first event for each event ID
within a session. A writer does not read the file to look for duplicates.

## Migration on dashboard start

1. Take the store lock `events/.migrate.lock` (exclusive create). If
   another dashboard holds it, skip the migration.
2. For each old session folder, read its event files in replay order.
   Append the events that the session's `.ndjson` file does not have yet,
   by event ID, with the normal locked append.
3. Delete each old file only after its event is in the `.ndjson` file.
   Remove the folder when it is empty.
4. Hooks can still write old files while an older Board executable is
   running. Migrate them at the next start. The reader reads both layouts
   until the migration is done.

The migration keeps every event, so the change agrees with the
requirement that reports persist until the user removes them.

## Reader

- Replay reads `events/*.ndjson` and any remaining old files, then sorts
  by timestamp and event ID, as today.
- A line that does not parse is skipped with a diagnostic. This also
  covers a cut-off last line after a crash.
- The dashboard keeps a byte offset for each file. Each refresh reads only
  the bytes after that offset, up to the last complete line, and applies
  the new events to the replay state that it keeps in memory. If a file is
  smaller than its offset, read the file again from the start.
- `src/Replay.cs` has uncommitted changes from another agent now. Make
  the incremental replay after those changes are in `main`.

## Requirements change

`requirements.md` section 6, replace:

> Publish complete event files atomically.

with:

> Append each complete event as one locked line to its session's NDJSON
> file. Skip an incomplete or malformed line with a diagnostic.

Update plan-004 with a pointer to this plan.

## Tests

- Many processes append to one session file at the same time: every line
  parses, and no event is lost or doubled.
- The same test with no lock, to record whether .NET appends safely
  without it. Only a record; the code keeps the lock.
- A cut-off last line: the reader skips it, and the next append starts on
  a new line.
- Migration: old files become one `.ndjson` file with the same events in
  the same order, and the old files are removed.
- Migration that is stopped part way and run again gives no duplicates.
- A store with both layouts replays the same sessions as before.
- Incremental read: new lines appear on the next refresh, and a file that
  became smaller is read again from the start.
- `BOARD_HOME` still isolates a test store.

## Done when

- The store on this Mac migrates to about 45 files with no lost events.
- A dashboard refresh with no new events reads no event data.
- The splash and the board start in less than 0.2 s on that store.
- All tests pass, and the Native AOT executable runs the same tests.

## Later, not in this plan

- `board prune` to remove the events of ended sessions on request.
- Keep only the latest `tool.*` events of a session. This needs a change
  to the requirement that reports persist.
- SQLite in WAL mode, if Board needs queries across sessions or months of
  history.
