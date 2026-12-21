# Setup and removal

`board setup <client>` previews user-level hook and MCP changes. Only
`--apply` writes files. Use the published executable's absolute path.

Supported clients: `codex`, `claude`, `grok`.

## Preview

```sh
board setup grok
board setup claude
board setup codex
```

Preview prints the target paths and commands and writes nothing.

## Apply

```sh
board setup grok --apply
```

Apply preserves unrelated settings, existing handlers, permissions, and
hook trust. Repeating the same setup does not add duplicate Board entries.
Start or resume the client in a new process to load the changes.

## Paths

| Client | Hooks | MCP |
| --- | --- | --- |
| Grok Build | `~/.grok/hooks/board.json` | `~/.grok/config.toml` |
| Claude Code | `~/.claude/settings.json` | `~/.claude.json` (user scope, as `claude mcp add --scope user` writes it) |
| Codex CLI | `~/.codex/hooks.json` | `~/.codex/config.toml` |

Claude Code ignores an `mcpServers` entry in `~/.claude/settings.json`.
Setup removes the Board entry that earlier versions wrote there.

`HOME` selects the home directory when it is set. Tests use that to keep
setup away from the real user profile.

## Manual hook command

```sh
/absolute/path/to/board hook grok
```

The hook reads one JSON object from stdin and always exits 0 so the client
can continue if reporting fails.

## Manual MCP command

```sh
/absolute/path/to/board mcp
```

## Removal

Remove the Board hook entries and the `board` MCP server from the files
above. Leave unrelated handlers and servers in place.

## Jump to an existing Codex conversation

Board prefers a saved Ghostty link when that pane still matches the
session. If the pane was reused or the link is missing, it tries a unique
live thread ID in the pane title, then a unique conversation name in the
title. Two panes are ambiguous when both titles contain that same session
id or conversation name. The titles do not need to be identical, and the
panes do not need to belong to the same agent. If jump cannot verify a
unique pane, **J** opens the pane picker.
**L** links the selected slot without moving focus. Board never types
into the agent terminal.
