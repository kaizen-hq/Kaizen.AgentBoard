# Plan 003 — Reporting protocol v1

**Status:** Draft  
**Date:** December 19, 2026  
**Depends on:** plan-002

Define the v1 event contract used by `board emit`, hooks, and MCP.
Reconstruct the contract from `requirements.md` and write `docs/protocol.md`.
The original `protocol.md` is not required.

## Envelope

Each event identifies:

| Field | Meaning |
| --- | --- |
| `v` | Protocol version. v1 only. |
| `sessionId` | Opaque session identity |
| `eventId` | Observation identity |
| `at` | Timestamp |
| `via` | Source: script, hook, mcp, or equivalent |
| `kind` | Event type |
| `data` | Fields for that kind |

Reject unsupported versions and event types before writing to disk.

## Report kinds agents send

- `check_in` — names the assignment
- `update_status` — milestone; may pass `resolvedRequestId`
- `set_progress` — nonnegative current; optional units; optional positive
  total that is at least the current value
- `request_attention` — exact question, blocking flag, optional
  recommendation; returns a request ID and does not wait
- `complete` — success or failure with a summary
- `check_out` — closes the session

Hooks also emit lifecycle, prompt, subagent, tool, permission, and
notification observations. Exact hook `kind` names are part of this plan's
write-up.

## Rules

- `board emit` fills missing `v`, `eventId`, `at`, and `via`
- Session ID may come from `BOARD_SESSION_ID`
- A retry of the same session and event ID is accepted without a second write
- Keep only recognized fields
- Discard raw hook payloads, prompts, tool inputs, and outputs
- Never accept a destination or command from a report

## Done when

- `docs/protocol.md` lists every accepted `kind` and its `data` fields
- Invalid events fail with a diagnostic
- Emit retries are idempotent

## MCP tools

The six reporting tools are check in, update status, set progress, request
attention, complete, and check out.
