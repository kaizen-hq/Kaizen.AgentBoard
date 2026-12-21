# ADR-0035: board doctor packs one zip for an investigation

**Status:** Accepted  
**Date:** 2026-12-20

## Context

Problems on another machine needed several manual commands: the client
versions, the hook commands in each client config, a tar of the store,
and a way to copy it. One stale Homebrew path in a hook can stop all
reports from a client without an error, and that took many steps to find.

## Decision

- `board doctor [--out <file.zip>]` writes one zip. The default place is
  `~/Desktop/board-doctor-<time>.zip`, so the user can AirDrop it.
- The zip holds:
  - `doctor.txt`: the Board version and executable, the OS, the store
    path, the `codex`, `claude` and `grok` versions, Board's commands in
    each client config with `ok` or `MISSING` for its executable, the
    running `board mcp` and `board hook` processes with their parents,
    the session counts, replay diagnostics, and a list of problems with
    the command that fixes each one.
  - `client-entries.txt`: only the strings in client configs that run
    Board.
  - `list.json`: the output of `board list --all --json`.
  - `store/`: every file in the store.
- Doctor prints the report, each captured file with its size, and the
  zip's full path.
- Doctor never copies a whole client config file. Those files can hold
  API keys, tokens or account data.

## Consequences

- One command and one file transfer give an investigation what it needs.
- The store has session names, task text and working folders. The user
  decides where the zip goes.
- A new client needs its config paths in `Doctor.cs`.
