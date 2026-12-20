# Plan 007 — MCP reporting server

**Status:** Partial  
**Date:** December 19, 2026  
**Depends on:** plan-006

`board mcp` serves six reporting tools over stdin/stdout. Callers get
session and event IDs back so they can correlate reports.

## Tools

1. check in
2. update status
3. set progress
4. request attention
5. complete
6. check out

Exact tool names belong in `docs/protocol.md`.

## Session identity

Use, in order:

1. `--session <id>`
2. `BOARD_SESSION_ID`
3. a new ID for the server process

Independent sessions need distinct IDs. Disconnecting the MCP server alone
leaves the session unchanged.

## Done when

- A scripted MCP client can check in, ask a blocking question, and complete
- `--session` keeps the same slot across server restarts
- Server disconnect does not check the session out
