# Plan 017 — Board prune

**Status:** Draft  
**Date:** December 20, 2026  
**Depends on:** plan-006, plan-016

Give the user one command to remove stored events that the board no
longer needs. Requirements section 6 says that reports persist "until the
user removes them". This command is how the user removes them.

## Problem

- Each session keeps an NDJSON file forever (plan-016). Ended sessions
  stay on disk, and each replay still reads and sorts their events.
- About 95% of the events are `tool.started` and `tool.finished`. After a
  session ends, they have no use on the board.
- `slots.json`, `locations.json` and `aliases.json` keep entries for
  sessions that are gone.
- Old `events/<session>/` folders from before plan-016 stay on disk.

## Command

```
board prune [--ended] [--older-than <age>] [--session <id>] [--legacy] [--dry-run] [--yes]
```

| Option | Removes |
| --- | --- |
| `--ended` | the files of sessions that the board shows as ended (default when no selector is given) |
| `--older-than 7d` | only sessions whose last report is older than the age (`h`, `d`, `w`) |
| `--session <id>` | one session, ended or not |
| `--legacy` | the old `events/<session>/` folders from before plan-016 |
| `--dry-run` | prints what it would remove and removes nothing |
| `--yes` | does not ask; without it, `prune` lists the sessions and asks `y/N` on a terminal, and refuses when stdin is not a terminal |

Selectors combine with AND: `--ended --older-than 7d` removes sessions
that are ended and older than 7 days.

Output: one line for each session (slot, name, last report, events,
bytes), then a total. Exit code 0 when it succeeds, also when nothing
matches.

## Rules

- Never remove a live session without `--session`. "Live" uses the same
  rule as the board (`Replay.IsLive`), including the grace period.
- Remove a session completely: its `.ndjson` file, its slot, its saved
  location, and the aliases that point to it. A half-removed session must
  not come back as a ghost card.
- Order for each session: delete the `.ndjson` file first, then update
  `slots.json`, `locations.json` and `aliases.json` with the existing
  atomic writes. A failure part way leaves only map entries for a session
  with no events; replay already ignores those, and the next prune cleans
  them.
- A hook can append to a session at the moment it is pruned. Take the
  same file lock as an append before the delete. If an event arrives after
  the delete, the session starts again with a new file; that is correct.
- Also remove map entries that point to no event file.
- Never touch files outside `BOARD_HOME`'s store.

## Dashboard

- No automatic prune. The requirement keeps reports until the user acts.
- The help screen names `board prune --ended` when more than 20 ended
  sessions are stored. Later, a key can run the dry run and show it.

## Requirements change

Section 6, after "Reports persist until the user removes them", add:

> `board prune` removes the stored events of ended sessions, or of one
> named session, with their slot, location and aliases. It never removes
> a live session unless the user names it.

Add `prune` to the CLI help and `docs/`.

## Tests

- `--dry-run` lists ended sessions and removes nothing.
- `--ended --yes` removes ended sessions and keeps live ones; `list`
  shows the same live sessions before and after.
- `--older-than` keeps an ended session that is newer than the age.
- `--session` removes a live session.
- Slots, locations and aliases of removed sessions are gone, and no
  ghost card appears.
- Without `--yes` and with no terminal, `prune` refuses and removes
  nothing.
- `--legacy` removes old folders and leaves `.ndjson` files.
- Prune while 20 emits run for the same session: no error, no broken
  line, and either all those events remain in a new file or the session
  is gone.

## Done when

- `board prune --ended --yes` on this Mac removes the ended sessions and
  the board shows the same live cards.
- All tests pass, and the Native AOT executable runs them.

## Later, not in this plan

- Keep reports but drop old `tool.*` events of long sessions. This needs
  a rewrite of a session file under the lock, or a separate file for
  hook tool events.
