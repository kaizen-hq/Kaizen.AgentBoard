# ADR-0031: A question tool shows QUESTION until the operator answers

**Status:** Accepted  
**Date:** 2026-12-20

## Context

Codex 0.179.0 asks the operator with `request_user_input_async`. The tool
returns at once, and Codex then waits with other tools, for example
`clocksleep`. The answer arrives as the next prompt. Board showed the
session as WORKING, "Running clocksleep", while it waited for the
operator. On another machine, a Codex question showed as APPROVAL. A
`PermissionRequest` for the question tool is the likely cause. Claude
asks with `AskUserQuestion`, a synchronous tool.

## Decision

- Question tools: any tool name that contains `request_user_input`, and
  `AskUserQuestion`.
- When a question tool starts, or a permission request names one, the
  session gets an open nonblocking request. The card shows QUESTION and
  the first `question` text from the tool input. Without text, it shows
  "Answer the question in the terminal".
- The next `turn.started` clears it. The end of a synchronous question
  tool also clears it. The end of `request_user_input_async` does not.
- A permission request for a question tool does not create an approval.

## Consequences

- A Codex question stays in Needs You until the operator answers.
- If Codex ends the turn without an answer, the question stays until the
  next prompt.
