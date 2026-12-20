# Plan 020 — Explore agent connection capabilities

**Status:** Draft

**Date:** December 20, 2026

**Depends on:** plan-003, plan-007, plan-008, plan-016

Explore what Board can learn from connected agents and what the operator can
send back. This plan is discovery and small, disposable experiments; it does
not authorize a product implementation.

## Current baseline

- MCP tools report check-in, status, progress, attention requests, completion,
  and check-out. A request returns immediately with an ID; Board does not yet
  deliver an operator reply back to that caller.
- Client hooks report lifecycle, prompt, tool, permission, notification, and
  subagent events where each client provides them.
- Raw prompts, hook payloads, tool inputs, and tool outputs are discarded.
- Session IDs and available metadata vary by client. One client may provide a
  stable thread or session ID while another needs a report-receipt fallback.

Record the actual behavior and client/version used before proposing a shared
feature. Do not assume that MCP support also provides hooks, transcripts,
thread identity, or a way to act on a running agent.

## Questions to answer

### What can Board learn?

For each supported client, check whether its connection can provide:

- Stable agent, session, thread, and turn IDs
- Current task, user prompt, project, working directory, and branch
- Lifecycle and state changes, including idle, waiting, failed, and complete
- Tool names, tool status, errors, and approval requests
- Subagent identity, parentage, and lifecycle
- Progress, plan/checklist state, changed files, and test/build outcomes
- Model name, token usage, latency, or cost, when available
- Assistant text or a complete conversation transcript

Classify each field as **available automatically**, **available only when the
agent reports it**, **available through an optional host integration**, or
**unavailable**. Record reliability, latency, retention behavior, and any
client-specific setup.

### Can Board show full output?

Compare three sources:

1. Agent-authored structured MCP reports
2. Client transcript/session APIs or logs
3. Terminal pane capture or stdout/stderr capture

Determine whether each source provides the complete assistant output, user
prompts, tool activity, and streaming updates. Separate transcript capture from
terminal rendering: screen scraping may miss scrollback, hidden output, or
content that has not rendered. Identify behavior when a client restarts or a
session is pruned.

Do not put raw conversation content in the event store during exploration.
Use synthetic content or a temporary private fixture. Propose opt-in, access,
redaction, retention, and deletion rules before recommending transcript
storage. Include secret leakage and sensitive project data in the review.

### Can an operator reply or intervene?

Test the difference between resolving a Board question and delivering an
answer to the agent. Investigate whether a client can:

- Keep an MCP `request_attention` call pending until the operator answers
- Let the agent retrieve a reply later by request ID
- Accept a new message or tool result into an existing conversation
- Accept, deny, or satisfy a permission request programmatically
- Resume or stop a run through a supported client API

Distinguish **Board-only reply recorded**, **reply available to the agent on a
later MCP call**, and **reply injected into the active client conversation**.
These are separate capabilities. Do not treat marking a question resolved as
proof that the agent received the answer.

## Clients to investigate

1. Codex CLI, Claude Code, and Grok Build: verify the current hook and MCP
   behavior, including mixed MCP-plus-hook identity and what happens on client
   restart.
2. VS Code Copilot agent and Zed Agent: test local MCP setup, per-chat session
   identity, and any extension hooks or conversation APIs.
3. ChatGPT desktop: test the supported local MCP app/plugin path, what
   conversation metadata reaches tools, and whether there are lifecycle or
   reply callbacks.
4. External agents in VS Code/Zed: record which capabilities belong to the
   editor and which remain owned by the agent CLI.

Keep terminal navigation host support in plan-014. This plan may record a
dependency on a host adapter, but should not implement terminal or IDE focus.

## Method

1. Build a capability matrix with client name/version, integration type,
   available IDs, event/data fields, reply/control capabilities, setup effort,
   and evidence links or captured schemas.
2. Run a synthetic session per client: start, report work, ask a question,
   invoke a tool, create a subagent if supported, finish, restart, and attempt
   a reply. Record which events arrive and in what order.
3. Prototype transcript access only in an isolated fixture. Measure whether it
   is complete, incremental, bounded, and safe to retain; do not merge the
   prototype into Board.
4. Identify the smallest common protocol addition that preserves client-only
   fields without forcing them into a lowest-common-denominator schema.
5. Write a follow-up implementation plan with a recommended first slice,
   alternatives, user-visible behavior, privacy rules, migration needs, and
   acceptance checks.

## Deliverables

- A capability matrix for the clients above, with verified facts separated
  from assumptions
- An operator-reply flow diagram and a transcript/data-retention proposal
- A recommended short list of product opportunities, ordered by value and
  implementation effort
- A follow-up plan for the selected slice; no feature code in this plan

## Done when

- Every client has a documented result for session identity, structured
  reporting, lifecycle observation, transcript access, and reply/control
- Each result links to a reproducible test, client documentation, or an
  explicitly marked unknown
- Full-output handling has an opt-in and deletion proposal before any storage
  implementation is recommended
- The operator can distinguish a recorded question resolution from a reply
  that the agent actually received
- The follow-up plan states what should not be built and why
