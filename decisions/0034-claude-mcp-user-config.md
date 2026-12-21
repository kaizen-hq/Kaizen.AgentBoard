# ADR-0034: Claude setup writes the MCP server to ~/.claude.json

**Status:** Accepted  
**Date:** 2026-12-20

## Context

`board setup claude --apply` wrote the Board MCP server to `mcpServers`
in `~/.claude/settings.json`. Claude Code reads hooks from that file, but
it reads user MCP servers only from `~/.claude.json`. So no Claude
session had Board's MCP tools. Claude's hooks worked, which hid the
problem. On December 20, `claude mcp add --scope user` registered Board
by hand, and Claude Code then reported the server as connected.

## Decision

- Setup writes the hooks to `~/.claude/settings.json`, as before.
- Setup writes the server to `mcpServers.board` in `~/.claude.json`, in
  the form that `claude mcp add --scope user` writes: `type`, `command`,
  `args` and `env`.
- Setup removes `mcpServers.board` from `settings.json`, and removes
  `mcpServers` there if it is then empty.
- JSON files keep their text as written: setup does not escape `<`, `&`
  or non-ASCII characters.

## Consequences

- A new Claude session after setup has Board's MCP tools.
- `~/.claude.json` also holds Claude Code's own state, and Claude Code
  writes it while it runs. Setup replaces the file atomically, but a
  change that Claude Code makes during that moment can be lost. Run setup
  when no Claude session is busy.
