# Plan 022 — Balance powerful features with shareable data

**Status:** Draft

**Date:** December 21, 2026

**Depends on:** plan-020

ADR-0007 keeps Board's store small and safe to share: Board stores only
recognized fields and never reads conversation transcripts or terminal
contents. `board doctor` (ADR-0035) depends on that, because it zips the
whole store for someone else to read.

The same rule blocks features the operator wants:

- **See what an agent is doing** in more detail than its MCP reports:
  the current step, the last tool output, the plan, an error.
- **Answer an agent's question from the board**, instead of jumping to
  its pane.
- **Small facts that only a transcript holds**, such as Codex's approval
  reviewer. ADR-0037 makes that one narrow exception.

This plan investigates how Board can offer such features while the store,
and the doctor zip, stay safe to share. It is research and disposable
prototypes. It does not authorize product code. plan-020 asks what each
client can provide. This plan asks what Board may read, keep and share,
and how.

## Separate three questions

ADR-0007 answers three questions with one rule. Treat them apart:

1. **Read.** May Board look at a source, such as a transcript, a
   client's state database or a terminal's contents?
2. **Keep.** May Board write what it read to disk, and where, and for how
   long?
3. **Share.** May `board doctor` put it in the zip?

A live view could read a transcript and keep nothing on disk. A question
answer could keep the answer text but never share it. Doctor could share
only metadata by default. Each answer can differ for each kind of data.

## Data classes to define

Propose classes, and give each one rules for read, keep and share. A
starting point:

| Class | Examples | Keep | Share in doctor |
| --- | --- | --- | --- |
| Metadata | IDs, states, times, tool names, slot numbers | Store | Yes |
| Agent-reported text | MCP task, status, question, summary | Store | Yes, after a preview |
| Derived facts | Approval reviewer, model, turn count | Store as values | Yes |
| Live content | Transcript lines, last tool output, terminal text | Memory only | No |
| Operator input | Answers typed on the board | A separate file, with a retention limit | No, by default |
| Secrets | Tokens, keys, account data | Never | Never |

Find out whether this split holds for real data. For example: can a tool
name or a cwd hold private text? Are agent-reported texts as private as
transcripts?

## Feature questions

### Live view of an agent

- Which sources give the current step for each client: the transcript,
  the client's app-server API, the client's state database, or terminal
  capture? Use plan-020's capability matrix.
- Can Board show it from memory only, read when the Details view opens
  and dropped when it closes?
- What does it cost: file size, read time, battery while the board runs?
- How does Board keep secrets out of the screen, for example when the
  operator shares a screenshot?

### Answer a question from the board

- This needs a channel to the agent, not only transcript reading. Compare
  MCP elicitation, the Codex app-server API, Claude Code's channels or
  input APIs, Grok's equivalent, and sending keys to the terminal pane.
- Where does the answer text go, and who can read it later?
- How does Board prove that the agent received the answer (plan-020's
  "resolved versus received")?

### Board doctor

- Give doctor levels, for example:
  - **default:** metadata and derived facts, with free text replaced by
    its length and a hash;
  - **`--with-text`:** also agent-reported text, after a preview of what
    leaves the machine;
  - **never:** live content, operator input and secrets.
- Show the operator a manifest before the zip is written, and print what
  was left out.
- Check whether a redacted zip still finds the problems of the last two
  days: the stale Homebrew path, the silent hooks, the duplicate hooks,
  the orphan MCP card and the false purple cards. If it does not, find the
  smallest addition that would.
- Decide whether `board doctor` should scan the zip for secret patterns
  and refuse or warn.

## Method

1. List every feature request so far that the transcript rule blocked or
   made harder. Mark its value and the data class it needs.
2. For each client, prototype a read-only live view in an isolated
   fixture, from memory only. Measure cost, latency and format stability.
3. Prototype doctor levels on a copy of a real store. Compare what each
   level reveals with what each investigation needed.
4. Draft an ADR that replaces ADR-0007's single rule with the class
   rules. Keep ADR-0037 as a worked example of a derived fact.
5. Write a follow-up plan for the first feature slice, with its privacy
   rules and acceptance checks.

## Deliverables

- The data classes, with read, keep and share rules for each
- A table of blocked features, their value and the class each needs
- Doctor levels, with a sample manifest and the results of step 3
- A draft ADR to replace ADR-0007's single rule
- A follow-up plan for the first slice; no product code in this plan

## Done when

- Every blocked feature in the table has a class and a proposed rule
- The default doctor zip holds no free text and still diagnoses the
  recent cases, or the plan states which case it cannot diagnose and why
- The draft ADR states what Board will never read, keep or share
- The follow-up plan says what not to build, and why
