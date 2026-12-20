# ADR-0016: A local model coach, on a branch until verified

**Status:** Proposed  
**Date:** 2026-12-20

## Context

The operator wanted help to learn Board. A cloud model would send
board data off the machine.

## Decision

- `board coach` asks an OpenAI-compatible local model (Ollama by
  default) with a built-in guide and the current board state.
- Send data only to a loopback address unless
  `BOARD_COACH_ALLOW_REMOTE=1`. Send no session IDs, pane IDs, prompts
  or tool data.
- Keep it on branch `board-coach` until a real model is verified.

## Consequences

- The guide must stay in step with the dashboard keys.

## Sources

- commit `dc065c6`
- [plans/plan-015-local-model-coach.md](../plans/plan-015-local-model-coach.md)
