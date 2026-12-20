# Plan 012 — Acceptance tests

**Status:** Partial  
**Date:** December 19, 2026  
**Depends on:** plan-009, plan-010, plan-011

Cover the requirements acceptance examples. Tests may land earlier beside
the plan that implements each behavior; this plan is the checklist that
they all exist.

| Scenario | Expected result |
| --- | --- |
| Two agents use the same name and folder. One asks a question while Board is closed. | On reopening, two stable slots. Only the requester needs attention. |
| An agent asks a blocking question, receives a follow-up, then asks again. | BLOCKED → WORKING → BLOCKED. The same request appears once. |
| Two matched Ghostty panes acquire the same title and no distinct thread IDs remain visible. | Both detections return. Jump asks the operator to choose. Cancelling preserves focus. Titles match when both contain the same session id or conversation name. The panes do not need identical titles or the same agent process. |
| A terminal job exits or a cmux surface changes workspace. | Board declines the stale destination and leaves the request open. |
| A client already has hooks and another MCP server. | Preview changes nothing. Applying twice preserves those entries and adds Board once. |

Use `BOARD_HOME` for isolated stores. Live Ghostty tests need Automation
permission. cmux stale-destination coverage can use a simulated socket until
plan-014.

## Done when

- Each acceptance row has an automated or documented live check
- `docs/verification.md` records what was actually run on this Mac
