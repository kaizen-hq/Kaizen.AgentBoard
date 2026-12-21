# ADR-0036: Doctor finds failing hooks, and setup repairs them

**Status:** Accepted  
**Date:** 2026-12-20

## Context

On a second machine, every Codex card stayed WORKING or IDLE after 7:12
PM, while the agents kept sending MCP reports. The Codex app-server had
run since December 17 with the hook config it read then. That config
called `/opt/homebrew/Cellar/board/0.6.3/...`, which a Homebrew upgrade
deleted. Every hook failed without an error. `board setup codex --apply`
had fixed `hooks.json`, but the running app-server never read it again.
Without hook events, a new MCP session in one pane could not join its
card and showed as a separate `mcp` card.

Each client config there also had two Board hooks: the Homebrew build
and a development build. Setup replaced only the first Board hook it
found. The first doctor report said "none found" for all of this.

## Decision

- Setup keeps exactly one Board hook for each client event. It changes
  the first Board hook command to the current one and removes the
  others. Commands that are not Board's stay.
- Codex setup says that running Codex processes keep the old config, and
  gives the restart steps, including `pkill -f 'codex app-server'`.
- Doctor reports these problems:
  - more than one Board hook command for a client;
  - a running `board mcp` or `board hook` process whose program file no
    longer exists, with restart advice for the client that started it;
  - a client whose sessions have MCP reports more than 30 minutes after
    that client's last hook event.

## Consequences

- Running setup again repairs old and duplicate hooks.
- Setup cannot restart a running client. Doctor finds a client that
  still uses an old config, and says how to restart it.
- A long turn with no tool calls and frequent MCP reports can trip the
  30-minute check.
