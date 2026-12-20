# Plan 006 — CLI

**Status:** Draft  
**Date:** December 19, 2026  
**Depends on:** plan-005

Implement the non-interactive commands. The live dashboard is plan-009.

## Commands

| Command | Behavior |
| --- | --- |
| `board --help` | List commands and arguments |
| `board` with redirected input or output | Print a plain snapshot and exit |
| `board emit` | Read one JSON event from stdin; return event ID; idempotent retry |
| `board list` | Current sessions in slot order, plain text |
| `board list --json` | Versioned JSON snapshot with requests, progress, outcome, destination |
| `board run -- <command> [args...]` | Launch child with fresh `BOARD_SESSION_ID`; capture a local destination when possible; preserve args, cwd, streams, and exit status; create no task reports |

`board jump`, `board discover`, `board hook`, `board mcp`, and `board setup`
are specified in later plans. This plan wires their command names so
`--help` is complete.

## Snapshot rules

- Slot order
- READY appears as `review` in command-line snapshots
- Include underlying requests, progress, outcome, and available destination
  in JSON
- Temporary Ghostty grouping does not change CLI snapshots

## Done when

- Redirected `board` prints a snapshot and exits
- Concurrent `emit` from two sessions in the same directory creates two slots
- `board run` preserves the child's exit status
