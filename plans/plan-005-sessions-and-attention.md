# Plan 005 — Sessions and attention

**Status:** Draft  
**Date:** December 19, 2026  
**Depends on:** plan-004

Turn stored events into sessions, stable slots, and one primary state per
session. This is the core replay engine used by `board list` and the
dashboard.

## Identity

- Opaque `sessionId` is the identity
- Never merge sessions because they share a project, label, title, or MCP
  connection
- Assign a stable positive slot and keep it through reordering, reconnect,
  and restart
- Codex: per-call thread metadata
- Claude Code: session ID
- Grok Build: session metadata; if omitted, use the exact Board tool receipt
  from its hook
- Generic MCP: `--session <id>`, then `BOARD_SESSION_ID`, then a new ID for
  the server process
- Identified subagents get their own rows with a parent reference
- A child stopping does not close the parent

## Primary state

Choose the first applicable condition:

| Condition | Label | Section |
| --- | --- | --- |
| Current blocking question | BLOCKED | Needs You |
| Current nonblocking question or input notification | QUESTION | Needs You |
| Pending permission or permission notification | APPROVAL | Needs You |
| Reported failure | FAILED | Needs You |
| Reported completion | READY | Ready for Review |
| Closed session | ENDED | Ended |
| Work in progress | WORKING | Working |
| Discovered process without a report | DETECTED | Other Sessions |
| Open session with no other current state | IDLE | Other Sessions |

CLI snapshots call READY `review`.

## Questions

- Track each question by session and request ID
- A later user prompt or successful task completion moves existing blockers
  to Earlier questions (unresolved) in Details
- Those older requests leave the summary, wait time, attention count, and
  **N** navigation
- JSON marks them `earlier: true`
- The same request ID asked again becomes current and restarts wait time
- Only matching `attention.resolved` removes a request
- Nonblocking questions stay current across prompts and task completion
- Progress, tool activity, click, turn end, task failure, shutdown, or
  reopen alone leave a current blocker visible

## Permissions and work

- A permission observation is provisional
- Clear the matching approval when its tool finishes
- Clear approvals for a turn when it ends, and all approvals on close
- Tool denial or failure updates the message; it does not fail the task or
  resolve an explicit question
- A new task after an outcome resets progress and message
- A late stop for another identified turn cannot stop the current turn
- Closing preserves outstanding requests and the reported outcome
- Silence is neither success nor failure

## Done when

- Replay tests cover the blocking-question follow-up scenario
- Two sessions with the same name and folder keep distinct slots
- Slot numbers survive restart
