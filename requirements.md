# Agent Board requirements

**Current behavior · December 20, 2026 · Local build `1e9a931`**

This document describes current behavior. The reasons for each choice
are in [decisions/](decisions/README.md). The plans in [plans/](plans/README.md)
are the history of the work and are not updated.

Agent Board lets one person dedicate a terminal to monitoring multiple
agents on the same computer. The operator can see who needs a decision,
what is running and what is ready to review, then return to the right
terminal to respond. Each agent can keep using its own client and shell.

For example, several agents can work in the same directory across
different windows, tabs and splits. When one asks a blocking question,
its card shows **BLOCKED** with a heavy border and stays in its slot.
The operator selects it with its slot key, presses **J** to jump to the
waiting agent, answers in that pane and sees work resume on Board.

## 1. Operate locally

- Run `board` in an interactive terminal to open the live dashboard.
  On an empty board, show how to connect a client or send a first report.
  When input or output is redirected, print a plain snapshot and exit.
  List commands and arguments with `board --help`.
  Show the current version in the dashboard header and on the help page.
  Show system CPU and memory on the far right of those headers, and
  refresh them about once a second.
  Keep the same edge space after that pair as before the header title.
  Keep the help header flush with the top and left edges.
  Keep a margin above and left of the help logo and the text below it.
- On start, show a boot splash: a self test, the live agents as a list,
  then the list turns into the cards. Any key skips it.
  `BOARD_SPLASH=0` turns it off.
- Accept reports whether the dashboard is open or closed. Rebuild the
  current view on startup. No central service, network listener, account
  or remote repository is required by Board.
- Allow independent sessions to report concurrently, including several
  sessions from the same client in the same directory. Starting an agent
  through Board is optional.
- Keep reporting, viewing and terminal focus independent. A client can
  report without a known pane. A discovered pane can be reachable before
  the agent reports anything. An unsupported terminal still gets the
  dashboard and manual navigation hints.

## 2. Collect reports and identify sessions

The [v1 reporting protocol](protocol.md) is the common contract for scripts,
client hooks and the Model Context Protocol (MCP) server. An event describes
one observation for one session. Work, open questions and a terminal
destination can coexist in that session.

Each event identifies the session (`sessionId`), observation (`eventId`),
time (`at`), source (`via`), protocol version (`v`) and event type (`kind`).
The type determines which fields belong in `data`. For scripts, `board emit`
supplies missing version, event ID, timestamp and source. It can take the
session ID from `BOARD_SESSION_ID`. Reject unsupported versions and event
types before writing to disk.

| Entry point | Required behavior |
| --- | --- |
| `board emit` | Read one JSON event from standard input. Return its event ID on first write. Accept a retry of the same session and event ID without a second write. Reject invalid input with a diagnostic. |
| `board hook <client>` | Passively translate one supported hook from `codex`, `claude` or `grok`. Observe lifecycle, user prompts, subagents, tools and permission or notification events where available. Ignore unknown or unusable observations. Reporting failures must leave the client free to continue. |
| `board mcp` | Serve six reporting tools over standard input and output. Return session and event IDs so callers can correlate reports. Support `--session <id>` as a stable fallback. |
| `board run -- <command> [args...]` | Launch the requested child with a fresh `BOARD_SESSION_ID` and capture a local destination when possible. Preserve the arguments, working directory, terminal streams and child exit status. The launcher creates no task reports by itself. |
| `board list` and `board list --json` | Return the current sessions in slot order as plain text or a versioned JSON snapshot. Include the underlying requests, progress, outcome and available destination in JSON. |

### What agents report

- `check_in` names the assignment. `update_status` reports a milestone
  and can mark a specific question resolved.
- `set_progress` reports a nonnegative current value and optional units.
  A supplied total must be positive and at least as large as the current
  value.
- `request_attention` records the exact question, whether it blocks work
  and any recommendation. It returns a request ID without waiting for
  the operator's answer.
- `complete` reports success or failure with a summary. `check_out` closes
  the session. Disconnecting the MCP server alone leaves the session
  unchanged.

Hooks alone cannot supply the agent's intended task or exact question.
A script can report the same facts through `emit`.

### Which session owns a report

- Use an opaque session ID for identity. Never combine reporting sessions
  based on a shared project, label, terminal title or MCP connection. One
  exception: Grok starts one `board mcp` process for each Grok process.
  When the time-matched reports of an MCP session all belong to one Grok
  agent or its subagents, that agent owns the MCP session. Its other
  reports go to the matching family member, or else to the owner
  ([ADR-0032](decisions/0032-grok-owns-its-mcp-session.md)).
  Assign a slot from 1 to 12 and keep that slot while the session stays
  live, including across reordering, reconnection and Board restarts.
- Match Codex per-call thread metadata, the Claude Code session ID and
  Grok Build session metadata to their respective hook identities. When
  Grok omits the identity, use the exact Board tool receipt from its hook
  to associate that call and any resolution. Otherwise, pair an MCP report
  with the one agent whose Board tool hook ran within 2 seconds of it.
  Unmatched calls can appear separately.
- For a generic MCP client, use the explicit fallback session ID, then
  `BOARD_SESSION_ID`, then a new ID for the server process. Independent
  sessions need distinct IDs.
- Keep identified subagents on separate rows with their parent reference.
  A child stopping must not close the parent. A stopped subagent ends
  and leaves the live board. A subagent card shows `↳` before its name
  and a `sub of <parent> · slot <n>` line in place of the task. An
  unnamed subagent uses its agent type (for example `explorer`) as its
  name. A subagent has no pane of its own, so **J**, Space and **L** do
  nothing on it ([ADR-0029](decisions/0029-subagents-have-no-pane.md)).
  A new subagent starts in the list and takes no slot. The operator can
  place it on the board. Later reports leave a placed subagent in its
  slot, and leave an unplaced subagent in the list.

## 3. Show who needs attention

Use **one primary state per card or row**. Choose the first applicable condition
below. Keep the underlying work, requests and outcome available in Details.

| Condition, in priority order | Row label | Section |
| --- | --- | --- |
| Current blocking question | BLOCKED | Needs You |
| Current nonblocking question or input notification | QUESTION | Needs You |
| Pending permission observation or permission notification | APPROVAL | Needs You |
| Reported failure | FAILED | Needs You |
| Turn ended or reported completion, within the last 20 minutes | READY | Ready for Review |
| Closed session without a higher-priority state | ENDED | Hidden from the live board |
| Work in progress, with a report in the last 30 minutes | WORKING | Working |
| Work in progress, with no report for 30 minutes | STALE | Other Sessions |
| Discovered process without a report | DETECTED | Other Sessions |
| Open session with no other current state, or ready for more than 20 minutes | IDLE | Other Sessions |

STALE is a dimmer gray than IDLE. New activity shows WORKING again.
Outstanding questions and approval requests stay visible while a session
is quiet. When a tool finishes, clear the matching `Running` message.

A Codex memory agent, such as `memories_v2`, stays in the list and takes
no slot. A Codex thread whose working folder is `memories_v2` is a memory
agent. The same label on a Grok or Claude session does not make that
session a memory agent. A session that is on the list, with no report for
one hour and with no open question or approval, leaves the live board and
the list. A later report brings it back: a Codex memory agent returns to
the list, and any other session takes the first free slot. A session that
still holds a slot stays on the board.

**X** removes the selected agent from its slot and leaves it in the list.
The next hook or report gives that session the first free slot.

A question tool is a question, not an approval: Codex `request_user_input`
and `request_user_input_async`, and Claude `AskUserQuestion`. When the
tool starts, or when a permission request names it, the card shows
QUESTION with the first question text from the tool input. The answer
clears it: the next prompt for Codex, or the end of the synchronous tool
([ADR-0031](decisions/0031-question-tools.md)).

In stable mode, the default, each session stays in its slot and its card
or row shows the state. In missions mode, show **Needs You** first,
followed by **Working**, **Ready for Review** and **Other Sessions**.
Within Needs You, sort blocked sessions first, then approvals, questions
and failures. Break ties by slot. The
command-line snapshots call the dashboard's READY state `review`.
Ended sessions leave the live dashboard and `board list`. Their reports
stay in the store. `board list --all` still shows them. The board has
twelve slots. When a session ends, its slot becomes empty. A new session
takes the lowest empty slot, unless it is a subagent. If that same
session reports again, it returns to its old slot when that slot is still
empty, otherwise the lowest empty slot. A subagent returns to its old
slot only when the operator has placed it. A session with no stored
events keeps its slot until it ends, a defrag or a prune. The overflow
list under the cards fills one column down to the footer, then opens the
next column to the right. When the columns fill the width, more items
continue below and the board can scroll.

### When a question stops blocking work

1. Track each question by session and request ID. Keep the question,
   recommendation and measured progress together. A new request ID can
   coexist with other requests in the same session.
2. A later user prompt (`turn.started`, including a follow-up in the
   same turn) or successful task completion (`task.completed`) moves
   existing blockers to **Earlier questions (unresolved)** in Details.
   Show current work or the result. Exclude those older requests from
   the summary, elapsed wait time and attention count.
3. Preserve the request ID and original blocking flag. The JSON snapshot
   marks the older request with `earlier: true`. If the agent asks again
   using the same ID, make it current and restart its wait time. Editing
   an already current request keeps its original wait time.
4. Only a matching `attention.resolved` removes a request. An agent can
   send it by passing `resolvedRequestId` to `update_status`. Nonblocking
   questions stay current across prompts and task completion.
5. Progress, tool activity, a click, a turn ending, task failure, shutdown
   or reopening alone must leave a current blocker visible.

### Permissions and work status

A permission observation is provisional because the client may handle it
automatically. Clear the matching approval when its tool finishes. Clear
approvals for a turn when it ends, and all approvals when the session
closes. A tool denial or failure updates the message. It does not by
itself fail the task or resolve an explicit question.

A Codex approval that Codex's auto-review ("Approve for me") decides
stays APPROVAL and purple. Its card adds a robot mark, 🤖, to the title
and shows "🤖 auto-review" on its state line, when every open approval on
the card is auto-reviewed
([ADR-0037](decisions/0037-codex-auto-review-mark.md)).

Changing the current task or checking in with a task after an outcome
resets the old progress and message. A late stop for another identified
turn cannot stop the current turn. Closing a session preserves outstanding
requests and the reported outcome. Silence alone establishes neither
success nor failure.

## 4. Use the dashboard

- Refresh as reports arrive and periodically rescan for missed changes.
  Show session, attention, working and review counts as space allows.
  Preserve selection by session as rows move. A click must act on the
  session displayed when the operator selected it.
- Show the slot, status, name, client, task, current question or status,
  progress and age. Larger cards also show the progress bar, the rest of
  a long question and the project.
- With a chosen card grid, size the cards to fit the window, from 12 × 3
  up to 72 × 14 cells. A narrow card title drops the slot key hint, then
  the state word, and keeps the slot and the state symbol. Scroll, with a scroll bar that follows the
  selection, only when the cards would be smaller. A short card keeps the
  name and the state first. Auto flows 34 × 7 cards. Measure age from the primary question, the first
  pending approval or the last report, in that order. Adapt to resizing
  and narrow terminals. Use readable text labels with or without color.
  Restore terminal input and display settings on exit.
- Show the selected session's task, project, latest report, progress,
  questions, recommendations, permissions, identifiers, update time and
  navigation information in scrollable Details when available.
- For Codex, use the conversation name from the local session index
  matched by exact thread ID. Pick up `/rename` without a restart.
  Show a different check-in label in Details. Fall back to the reported
  name, project, client or session ID when a conversation name is missing.
  Label an unmatched detected pane by device.

| Operator action | Control |
| --- | --- |
| Select a row or card | Arrow keys, or type the slot key: 1–9, 0, -, = |
| Scroll Details | ↑ and ↓, wheel, Page Up/Down, Home/End |
| Open Details or return | Enter or Esc |
| Jump to a session | Click a row, press **J** or Space, or run `board jump <slot>` for any slot. On an empty slot or a subagent, **J** and **L** show in dark gray in the footer and do nothing. |
| Show live sessions that have no slot | List under the twelve cards |
| Place or swap the selected agent into a slot | **P**, then the destination slot key |
| Defrag live sessions into the first slots | **D** |
| Switch cards and list | **V** |
| Switch stable and missions | **M** |
| Choose the card columns: auto, or a divisor of the slot count (1, 2, 3, 4, 6, 12) | **G** and Shift+G, or `board --columns <n>` |
| Link the selected slot to a Ghostty pane on macOS | **L** |
| Show or close help | **?** or F1; Esc closes |
| Exit the dashboard | **Q** or Ctrl+C |

## 5. Return to the correct terminal

**Jump targets an existing pane.** Never type into an agent's terminal, approve
a tool or answer a question. Recheck the destination at jump time. If
Board cannot verify a unique target, offer a choice where supported or
explain how to switch manually. Report focus success only after confirmation.

### Ghostty on macOS

- **Discovery.** **L** and **J** rescan Ghostty panes when they need a
  destination. Use process and terminal metadata. Choosing a pane in the
  picker is enough.
- **Jump.** Prefer a valid saved link or registration. Check the device,
  foreground process, process start time and available terminal ID. For
  a Codex thread without a usable Ghostty destination, try a unique live
  thread ID, then an exact, unique leading conversation name. Reject
  conflicting IDs and ambiguous matches. See the supported
  [title formats](setup.md#jump-to-an-existing-codex-conversation).
  If jump cannot verify a unique pane, **J** opens the pane picker.
  The picker lists the panes whose titles match the session first, says
  how many match, and starts the mark on the first match.
- **Manual linking.** Let the operator stay in Board, browse live panes by
  window, tab, title and device, and select with arrows or a click. A
  unique explicit `codex resume` ID may suggest a pane. Require **Enter**
  to confirm a new link. Recheck ownership and reject a changed target.
  **L** links an open reporting session without moving focus. The Jump
  picker links and focuses it. **Esc** cancels and **U** removes a saved
  link from the picker. **R** refreshes the list. An ended Codex session
  can jump once to a live pane without reopening the session or saving a
  new link.

### Other hosts

Board has no cmux adapter yet. A cmux adapter is part of
[plan-014](plans/plan-014-later-hosts-and-roadmap.md)
([ADR-0028](decisions/0028-cmux-deferred.md)). Other hosts, cmux
included, use manual navigation.

## 6. Configure clients and protect local data

- `board setup <client>` previews user-level hook and MCP changes for
  one client without writing files. Show the target paths and commands.
  Only `--apply` writes the changes. Use the published executable's absolute
  path. For a Homebrew install, use the stable link in the prefix's
  `bin` folder, not the versioned `Cellar` path that an upgrade deletes
  ([ADR-0030](decisions/0030-setup-stable-homebrew-path.md)).
  For Claude Code, write the hooks to `~/.claude/settings.json` and the
  MCP server to `~/.claude.json` at user scope, and remove the Board
  entry from `mcpServers` in `settings.json`
  ([ADR-0034](decisions/0034-claude-mcp-user-config.md)). Preserve unrelated settings, existing handlers, permissions and
  hook trust. Repeating the same setup must avoid duplicate entries.
  Setup keeps exactly one Board hook for each client event, and replaces
  or removes any other Board hook command, so running setup again
  repairs an old path or a second build
  ([ADR-0036](decisions/0036-doctor-checks-and-setup-repair.md)).
- Stop on conflicting or invalid configuration, unsafe file replacement
  or a detected concurrent edit. If a later write fails, restore earlier
  writes where safe. Report any file that needs manual recovery.
  [Manual setup and removal](setup.md) remain available. Start or resume
  the client in a new process to load changes. Earlier activity cannot be
  recovered from hooks that were absent.
- Store events, slot assignments and terminal locations separately under
  the user's local application data directory. Support an absolute
  `BOARD_HOME` shared by participating processes for an isolated store.
  Restrict newly created store files and directories to their owner on
  Unix. Reports persist until the user removes them.
- Keep the events of each session in one NDJSON file. Append each
  complete event as one line while holding an exclusive lock on the file.
  Replay by timestamp and then event ID, deduplicating within a session.
  Skip malformed or incomplete stored lines with a diagnostic and continue
  showing valid sessions.
- Keep only recognized fields. Sanitize display text. Discard raw hook
  payloads, prompts, tool inputs and outputs. Never read terminal contents
  or conversation transcripts, or accept a destination or command from
  a report. One exception: for a Codex approval, read only the turn's
  `approvals_reviewer` from the conversation file and store only whether
  the approval is auto-reviewed
  ([ADR-0037](decisions/0037-codex-auto-review-mark.md)). Use live titles and inferred conversation names only in memory.
  Never copy them into events, saved bindings or shell snapshots.
- Treat the store as private to one operating-system user. Other processes
  running as that user can read or change it. Agents and scripts must
  keep secrets and sensitive data out of free-text reports.
- `board doctor` writes one zip for an investigation and prints the files
  it captured and the zip's full path. The default place is the Desktop;
  `--out` sets another. The zip holds the whole store, the board snapshot
  as JSON, the client versions, the running `board` processes and their
  parents, and only Board's own hook and MCP commands from client configs,
  each marked when its executable is missing. It never copies a whole
  client config file, because those can hold keys or account data
  ([ADR-0035](decisions/0035-doctor-package.md)).
  Doctor reports as problems, each with the command that fixes it: more
  than one Board hook for a client, a running `board` process whose
  program file is gone, and a client whose agents send MCP reports more
  than 30 minutes after its last hook event
  ([ADR-0036](decisions/0036-doctor-checks-and-setup-repair.md)).

## 7. Build and support boundaries

The [file-based application](board.cs) uses C# 15, .NET 11, Hex1b,
the MCP C# SDK and Tomlyn. Publish Native AOT builds per operating system
and CPU. Keep the matching Hex1b native library beside the executable
for interactive use. [Build instructions](README.md#build-from-source)
and [verification evidence](docs/verification.md) cover the exact packages.

| Target or integration | Current evidence |
| --- | --- |
| macOS on Apple silicon | Native build and dashboard exercised. Real Ghostty discovery, grouping and focus verified. Ghostty scripting may need macOS Automation access. |
| Linux ARM64 and x64 | Native packages exercised in Linux containers. x64 ran under emulation. Standalone Ghostty focus is macOS-specific. |
| Windows | A planned `board.exe` target. Packaging, terminal behavior and focus remain unverified. |
| cmux | Not supported. Planned in plan-014. |
| Codex CLI, Claude Code and Grok Build | Hook and MCP adapters implemented. Local client tests used disposable profiles and scripted model replies. Actual reporting depends on client configuration and agent participation. |

The [roadmap](plans/README.md) tracks additional terminals and clients,
expandable subagent trees, history and search, inactivity detection,
desktop alerts, replies from Board and remote agents. Those features
are outside the current requirements.

## 8. Acceptance examples

| Scenario | Expected result | Checks |
| --- | --- | --- |
| Two agents use the same name and folder. One asks a question while Board is closed. | On reopening, Board shows two stable slots. Only the requester needs attention. | `Two_sessions_keep_stable_slots_and_only_requester_needs_attention` |
| An agent asks a blocking question, receives a follow-up, then asks again. | The row moves from BLOCKED to WORKING and back to BLOCKED. The same request appears once. | `Blocking_question_follow_up_then_same_request_returns` |
| Two matched Ghostty panes acquire the same title and no distinct thread IDs remain visible. | Both detections return. Jump asks the operator to choose. Cancelling preserves focus. Titles match when both contain the same session ID or conversation name. The panes do not need identical titles or the same agent process. | `Jump_asks_to_choose_when_two_pane_titles_match_one_session`, `Ambiguous_jump_in_the_dashboard_lists_both_panes_and_cancel_returns_to_the_board`, live check in [verification](docs/verification.md) |
| A Ghostty pane closes, or its terminal job exits. | Board declines the stale destination and leaves the request open. | `Jump_declines_a_closed_ghostty_pane_and_leaves_the_request_open`, `Jump_declines_a_pane_whose_job_exited_and_leaves_the_request_open` |
| A client already has hooks and another MCP server. | Preview changes nothing. Applying twice preserves those entries and adds Board once. | `Setup_preview_writes_nothing_and_apply_is_idempotent`, `Codex_setup_preview_and_apply_preserve_existing_mcp`, `Grok_setup_preview_and_apply_preserve_existing_mcp` |

The checks are tests in [tests/Board.Tests/CliTests.cs](tests/Board.Tests/CliTests.cs). `BOARD_PANES_FILE` gives the
tests a fixed list of Ghostty panes in place of a live Ghostty. The cmux
stale-destination row moved to plan-014 with the cmux adapter
([ADR-0028](decisions/0028-cmux-deferred.md)).
