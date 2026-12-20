# Plan 008 — Client hooks

**Status:** Draft  
**Date:** December 19, 2026  
**Depends on:** plan-006

`board hook <client>` passively translates one supported hook from `codex`,
`claude`, or `grok`.

## Behavior

- Observe lifecycle, user prompts, subagents, tools, and permission or
  notification events where the client provides them
- Ignore unknown or unusable observations
- Reporting failures leave the client free to continue
- Hooks cannot supply the agent's intended task or exact question; those
  still come from MCP or `emit`

## Identity

- Codex: per-call thread metadata
- Claude Code: session ID
- Grok Build: session metadata, with Board tool-receipt fallback
- Unmatched calls can appear separately

## Local clients

- Grok Build
- Claude Code 2.1.353
- Codex CLI 0.179.0

Tests use disposable profiles. Live reporting still depends on client
configuration and agent participation.

## Done when

- Each client hook can record a start, a prompt, and a stop without blocking
  the client
- A hook failure exits without failing the client command
- Unknown hook payloads are ignored
