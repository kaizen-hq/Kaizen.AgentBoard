# Plan 002 — Repo and executable skeleton

**Status:** Draft  
**Date:** December 19, 2026  
**Depends on:** none

Stand up a file-based .NET 11 Native AOT app that publishes a `board`
executable. This plan creates the empty command surface. Later plans fill
in behavior.

## Decisions

- Reconstruct from `requirements.md` only. The original `da9a474` source
  and the missing docs are not required.
- File-based `board.cs`, with `#:include` for the other source files.
- No Aspire. Board is a standalone local binary.
- First verified target: macOS Apple silicon + Ghostty.

## Requirements covered

- Section 1: `board`, `board --help`
- Section 7: C# 15, .NET 11, Hex1b, MCP C# SDK, Tomlyn, Native AOT

## Local toolchain

- SDK: .NET 11.0.101
- Aspire CLI 17.0.2 is installed and unused by Board.
- Ghostty 1.4.0, Grok Build, Claude Code, and Codex CLI are present.
- cmux is not installed.

## Shape

```
board.cs
src/
docs/
requirements.md
plans/
tests/
```

`board.cs` is the file-based application. Other `.cs` files live in `src/`
and are pulled in with `#:include`. Tests stay in a separate test project.

Pin in `board.cs`:

- Target framework `net11.0`
- Native AOT publish
- `Hex1b` 0.176.0
- `ModelContextProtocol` 2.5.0
- `Tomlyn` 2.11.6

Exact package pins can move at implementation if a restore proves a
different version is required for Native AOT on .NET 11.

## Commands to stub

`board --help` lists:

- `board`
- `board emit`
- `board hook <client>`
- `board mcp`
- `board run -- <command> [args...]`
- `board list` / `board list --json`
- `board jump <slot>`
- `board discover`
- `board setup <client>`

Unknown commands exit nonzero with a diagnostic.

## Done when

- Publishing `board.cs` produces a native `board` for `osx-arm64`
- `board --help` prints the command list
- The Hex1b native library can sit beside the executable for later TUI work
