# ADR-0037: Read Codex's approval reviewer from the conversation file

**Status:** Accepted  
**Date:** 2026-12-21

## Context

With Codex's "Approve for me" (`approvals_reviewer = "auto_review"`),
Codex still runs the `PermissionRequest` hook before its reviewer
decides. The hook input has no reviewer field. So every auto-reviewed
command turned a card purple although nothing waited for the operator.
The reviewer can differ for each agent and each turn, so a global Board
setting cannot be correct.

Codex writes a `turn_context` record for each turn in the conversation
file. The record holds `turn_id` and `approvals_reviewer`. The hook input
gives that file as `transcript_path`, and gives `turn_id`.

ADR-0007 says Board never reads conversation transcripts.

## Decision

- This is the one exception to ADR-0007's transcript rule. ADR-0007
  stays in force for everything else.
- For a Codex `PermissionRequest` hook only, Board reads the file at
  `transcript_path` backward from its end, at most 64 MiB, until it finds
  the `turn_context` record for the hook's `turn_id`.
- Board parses only lines that contain `"turn_context"`. It skips every
  other line as text. It reads only `turn_id` and `approvals_reviewer`.
- Board stores one value on the approval event: `autoReview`, true or
  false. It stores nothing else from the file.
- When the file is missing, unreadable or has no matching record, Board
  stores no value.
- An auto-reviewed approval stays APPROVAL and purple. The card adds a
  robot mark, 🤖, to its title and shows "🤖 auto-review" on its state
  line. The mark shows only when every open approval on the card is
  auto-reviewed.

## Consequences

- The operator sees at a glance which purple cards Codex decides alone.
- The Codex file format is internal. If it changes, the mark goes away
  and the card is purple as before.
- plan-022 investigates whether more transcript-based features are worth
  their privacy cost.
