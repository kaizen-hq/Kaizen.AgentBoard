# Plan 016 — NDJSON event store

**Status:** Done  
**Date:** December 20, 2026  
**Depends on:** plan-004, plan-009

Keep the events of each session in one NDJSON file. Append each event as
one locked line. Read only new lines on each refresh.

Decision (December 20, 2026): no migration. The new store starts empty.
Board ignores the old `events/<session>/` folders; the user can delete
them.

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
events/<session>/           old layout: ignored, not migrated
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

## Reader

- Replay reads `events/*.ndjson`, then sorts by timestamp and event ID,
  as before.
- A line that does not parse is skipped with a diagnostic. This also
  covers a cut-off last line after a crash.
- The dashboard keeps a byte offset for each file. Each refresh reads only
  the bytes after that offset, up to the last complete line, and applies
  the new events to the replay state that it keeps in memory. If a file is
  smaller than its offset, read the file again from the start.
- The store keeps the parsed events of each file in memory, so a replay
  parses only new lines. `Replay.Build` did not change.
- Spinners make the dashboard draw about 27 frames each second. The
  dashboard replays at most every 250 ms, and at once after a link,
  unlink or slot move.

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
- A cut-off last line: the reader skips it, and the next append starts on
  a new line.
- `BOARD_HOME` still isolates a test store.

## Results

Measured on this Mac with a copy of the real store (14,088 events):

- Files: 14,211 files and 55 MB on disk became 40 files and 6.7 MB.
- `board list`: 0.25 s.
- Dashboard with a spinner on screen: main used a full CPU core and drew
  about 1 KB each 10 s. Now it uses 18% of a core and draws each frame.
- 300 parallel `board emit` processes into one session: all 300 lines
  whole, no errors. With the lock removed as a test: 4 and 2 events of
  300 were lost (overwritten), and no line was broken. So .NET does not
  append safely without the lock; the lock stays.

Tests added: one file for each session with owner-only access; 40
parallel emits; a cut-off last line; a repeated event ID.

## Later, not in this plan

- Incremental replay state, so a refresh with new lines does not sort
  all events again.
- `board prune` to remove the events of ended sessions on request.
- A separate file for hook tool events, if Board must later keep reports
  but remove old tool events.
- Keep only the latest `tool.*` events of a session. This needs a change
  to the requirement that reports persist.
- SQLite in WAL mode, if Board needs queries across sessions or months of
  history.
