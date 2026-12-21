# ADR-0008: One primary state per card; READY for twenty minutes, then IDLE

**Status:** Accepted  
**Date:** 2026-12-19

## Context

A card must show the one thing that matters most. A finished turn is
worth a look, but not forever. Some hook events (session start, turn
end, idle prompt) first made cards look busy or blocked.

## Decision

- Each card shows one state, chosen by a fixed priority: BLOCKED,
  QUESTION, APPROVAL, FAILED, READY, ENDED, WORKING, DETECTED, IDLE.
- READY shows for 20 minutes after a turn ends or a task completes, then
  the card shows IDLE. The operator asked for 20 minutes on 2026-12-21.
  The first window was 5 minutes.
- Session start, turn end and idle prompts mean IDLE, not WORKING.
- Claude's `agent_needs_input` and open dialogs mean APPROVAL.

## Consequences

- The command-line snapshot calls READY `review`.
- An agent that finished long ago does not look like it needs review.

## Sources

- commit `7f53631`
- commit `5fa64a0`
- commit `6465b24`
- [requirements.md](../requirements.md) §3
