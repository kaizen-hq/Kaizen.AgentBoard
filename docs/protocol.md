# Agent Board reporting protocol v1

This is the common contract for scripts, client hooks, and the MCP server.
An event describes one observation for one session.

## Envelope

```json
{
  "v": 1,
  "sessionId": "opaque-session-id",
  "eventId": "opaque-event-id",
  "at": "2026-12-19T18:00:00Z",
  "via": "emit",
  "kind": "check_in",
  "data": {}
}
```

| Field | Meaning |
| --- | --- |
| `v` | Protocol version. Only `1` is accepted. |
| `sessionId` | Opaque session identity. Never merge sessions by name, folder, or title. |
| `eventId` | Observation identity. A retry of the same session and event ID is accepted without a second write. |
| `at` | Observation time. Replay sorts by `at`, then `eventId`. |
| `via` | Source such as `emit`, `mcp`, or `hook:grok`. |
| `kind` | Event type. Unknown kinds are rejected. |
| `data` | Fields for that kind. Unrecognized fields are discarded. |

`board emit` fills missing `v`, `eventId`, `at`, and `via`. It can take
`sessionId` from `BOARD_SESSION_ID`. Unsupported versions and kinds are
rejected before anything is written.

Reports never carry a terminal destination or a command to run. Raw hook
payloads, prompts, tool inputs, and tool outputs are discarded.

## Agent report kinds

| Kind | Required `data` | Optional `data` |
| --- | --- | --- |
| `check_in` | `task` or `name` | `name`, `task`, `project`, `client`, `message` |
| `update_status` | | `message`, `resolvedRequestId` |
| `set_progress` | `current` ≥ 0 | `total` > 0 and ≥ `current`, `units` |
| `request_attention` | `question` | `blocking` (default true), `recommendation`, `requestId` |
| `complete` | `ok` | `summary` |
| `check_out` | | |

`request_attention` returns immediately with a request ID. It does not wait
for the operator.

## Hook observation kinds

| Kind | Meaning |
| --- | --- |
| `session.started` | Client session started or resumed. The session is open and idle until work begins. |
| `session.ended` | Client session ended |
| `turn.started` | User prompt, including a follow-up. Current blockers become earlier. |
| `turn.ended` | Turn ended. Matching approvals clear. The session is ready for the next prompt. |
| `task.completed` | Successful completion. Current blockers become earlier. |
| `task.failed` | Turn or task failed |
| `tool.started` | Tool began |
| `tool.finished` | Tool finished. Matching approval clears, including a permission that named the tool but had no tool id. |
| `tool.failed` | Tool denied or failed. Does not fail the task. |
| `permission.pending` | Provisional permission observation |
| `notification` | Permission notification, input request, or idle prompt. An idle prompt means the session is waiting for the next user message. |
| `attention.resolved` | Matching request is removed |
| `subagent.started` | Identified subagent started |
| `subagent.stopped` | Identified subagent stopped. That subagent becomes ready, then idle. Parent stays open. |
| `destination.registered` | Local destination captured by Board, not by a report |

Hook `data` may include `client`, `cwd`, `turnId`, `toolName`, `toolUseId`,
`parentSessionId`, `agentId`, `notificationType`, and `message`.

## MCP tools

| Tool | Maps to |
| --- | --- |
| `check_in` | `check_in` |
| `update_status` | `update_status` |
| `set_progress` | `set_progress` |
| `request_attention` | `request_attention` |
| `complete` | `complete` |
| `check_out` | `check_out` |

`board mcp --session <id>` is the stable fallback. Otherwise MCP uses
per-call thread or session metadata, then `BOARD_SESSION_ID`, then a new ID
for the server process. When a client hook later sees the Board tool receipt,
Board binds that event to the hook session. Disconnecting the MCP server does
not check the session out.

## Session identity

- Codex: `thread_id` when present, otherwise `session_id`
- Claude Code: `session_id`
- Grok Build: `sessionId` / `session_id`; if omitted, a Board tool receipt
  or `BOARD_SESSION_ID`
- Identified subagents use `agent_id` and keep a parent reference
