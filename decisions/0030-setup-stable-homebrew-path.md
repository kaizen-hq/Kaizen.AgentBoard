# ADR-0030: Setup writes the stable Homebrew link

**Status:** Accepted  
**Date:** 2026-12-20

## Context

`board setup` writes the path of the running executable into the client
hooks and MCP configuration. The operating system gives the resolved
path. For a Homebrew install, that is the versioned folder, for example
`/opt/homebrew/Cellar/board/0.6.3/bin/board`. `brew upgrade` normally
deletes the old folder. The hooks then call a missing file, and Board
receives no events from that client. Nothing shows an error.

## Decision

- If the executable path contains a `Cellar` folder, and the prefix's
  `bin` folder has a file with the same name, setup writes that path, for
  example `/opt/homebrew/bin/board`.
- Other paths do not change.
- Tests set `BOARD_SETUP_EXE` to simulate the executable path.

## Consequences

- After one more `board setup <client> --apply`, Homebrew upgrades do not
  break the hooks.
- Codex may ask the operator to trust the changed hook commands again.
