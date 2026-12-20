# Plan 015 — Local model coach

**Status:** On branch `board-coach`, not merged  
**Date:** December 20, 2026  
**Depends on:** plan-006, plan-009

A local model teaches the operator how to use Board. It answers from a
built-in guide and the current board state.

## Where the code is

The code is on the branch `board-coach`, not on `main`. The branch adds:

- `src/Coach.cs`: the `board coach` command and the built-in guide
- `tests/Board.Tests/CoachTests.cs`: five tests with a fake local model
- `board.cs`: one `#:include src/Coach.cs` line
- `src/App.cs`: the `coach` command and its help text

To try it without a change to your working tree:

```sh
git worktree add ../agent-build-coach board-coach
cd ../agent-build-coach
dotnet board.cs -- coach --prompt
```

## What the branch does

- `board coach [question]` sends the guide, the live sessions, and the
  question to an OpenAI-compatible chat API, then streams the answer.
  With no question, it gives tips for the current board.
- `board coach --prompt` prints the messages without a model call.
  `board coach --offline` prints the guide.
- Defaults: Ollama at `http://127.0.0.1:11434/v1` with `gpt-oss:120b`.
  Change them with `BOARD_COACH_URL` and `BOARD_COACH_MODEL`. LM Studio
  uses `http://127.0.0.1:1234/v1`.
- Board sends data only to a loopback address unless
  `BOARD_COACH_ALLOW_REMOTE=1`. Board itself still opens no listener.
- The board state holds slot, state, client, name, status, progress,
  open questions, and whether a pane is linked. It holds no session IDs,
  pane IDs, prompts, or tool data.
- When no model answers, Board explains how to start one and prints the
  guide. Exit code 1.

## Verified on the branch

- The five coach tests pass.
- The Native AOT publish builds with no new warnings, and the native
  executable streams an answer from a fake local server.

## Before merge

- Verify with a real model on this Mac (M3 Max, 128 GB): answer quality
  and time to first token for `gpt-oss:120b` and a smaller fast model.
- Dashboard: in the help screen, a key asks the coach for a tip about
  the current board and shows the answer in a panel.
- Keep `Coach.Guide` the same as the dashboard help and the key footer.
  A test can compare the key names.
- Rebase on `main` before the merge.
