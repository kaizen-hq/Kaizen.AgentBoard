# Verification

**Date:** December 20, 2026  
**Machine:** macOS Apple silicon  
**SDK:** .NET 11.0.101

## Automated

`dotnet test tests/Board.Tests/Board.Tests.csproj` covers:

- two sessions with the same name and folder keep stable slots
- only the requester needs attention
- blocking question → follow-up → same request returns once
- emit retry is idempotent
- invalid event kinds fail
- `board run` preserves the child exit status
- hook parse failures exit 0
- Claude SessionStart records an idle session
- turn end and idle prompts leave a session ready and drop a leftover Running tool message
- a ready session stays ready at 19 minutes and becomes idle after twenty quiet minutes
- a working session with no report for 31 minutes shows stale, and a new report shows working again
- a finished tool clears the matching Running message
- a Codex memories_v2 session stays in the list with no slot
- a Codex thread whose working folder is memories_v2 stays in the list with no slot
- a Grok or Claude session with a memories_v2 label still takes a slot
- a session on the list with no report for an hour leaves the live list, and a later report returns a Codex memory agent to the list or another session to the first free slot
- X frees the selected slot until that session reports again
- a late turn end does not stop the current turn
- a missing Claude session file ends an orphaned Claude card
- ended sessions leave the live list and can return in the same slot
- a Grok hook receipt binds an MCP report to the calling session
- a nearby Board tool hook pairs an unmatched MCP report
- later tool activity reopens a session after MCP complete
- MCP check_out does not hide a live hook session
- agent_needs_input moves a working Claude session to approval
- a finished tool clears a permission that had no tool id
- a stopped subagent leaves working and approval, and the parent stays open
- a new subagent starts in the list with no slot, and a slot key can place it on the board
- Claude, Grok, and Codex setup preview writes nothing
- applying setup twice keeps existing handlers and MCP servers
- headless dashboard capture shows stable cards and each card's state
- the dashboard header shows CPU and memory on the far right, with the same edge space as the title
- a headless click selects the displayed empty slot, and Enter still opens Details
- Esc cancels place mode
- a thirteenth live session waits in overflow, and defrag packs twelve slots
- a long overflow list fills down to the footer, then opens a column to the right
- idle and working cards keep the same height
- jump declines a closed Ghostty pane, and a pane where a different
  process now runs, and the request stays open
- two pane titles that contain one session's name or ID make jump ask the
  operator to choose; the dashboard picker lists both panes, and Esc
  returns to the board without a link
- the link picker opens, takes Down, Up and Esc, and Enter links the
  marked pane
- a renamed Codex conversation shows its newest name
- each event is one NDJSON line in one owner-only file per session;
  concurrent writers keep every line whole; a cut-off last line is skipped
- card grids: auto flow, balanced fixed grids, fit down to 12 × 3, then
  scroll; **G** and `board --columns`

Jump and picker tests set `BOARD_PANES_FILE` to a fixed list of panes, so
they do not depend on the Ghostty windows that are open.

## Live on this Mac

- `board --help` on the Native AOT `osx-arm64` publish
- MCP `initialize`, `tools/list`, `check_in`, `request_attention`, and `complete`
- A scripted MCP `complete` left a blocked session BLOCKED, then marked an unblocked session `review` with outcome success
- `--session` kept the same MCP slot across a server restart, and disconnecting the server left the session open
- Codex setup preview and two applies against the real `~/.codex` profile kept 12 Board hooks, the existing `node_repl` MCP server, and hook trust hashes
- Ghostty discovery found four splits, including Claude Code and Grok, through the pane picker path
- After the dead-card fix, `board list` showed orphan Claude slot 5 as ended, and idle Claude/Codex sessions as idle
- After hiding ended cards, live `board list` omitted slots 4, 5, and 8
- After the MCP identity fix, live `board list` showed Grok Diesel in slot 1 and no separate MCP card
- Headless `board ui-capture` rendered live cards for Grok Diesel, John Ram, and Mary Lamb
- Live `board jump` focused the Grok, Claude, and Codex panes, then focus returned to Board
- Hex1b native library `libhex1binterop.dylib` sits beside the published
  executable
- December 20: the 0.6.3 native build in a pseudo-terminal opened the
  link picker with **L** and listed 5 live Ghostty panes; Down, Esc and
  **Q** worked. The 0.6.2 build and older froze at this step.
- December 20: live `board list` showed the renamed Codex session as
  Mary Lamb
- December 20, acceptance row 3, live: a second Ghostty pane got the
  title "John Ram copy" (different process). Slot 9's own pane was
  "◐ John Ram". With no saved link, `board jump 9` printed "several
  Ghostty panes match" and exited 1, and focus did not move. In the
  dashboard, **J** on slot 9 opened "Choose a Ghostty pane for slot 9"
  with both panes listed. **Esc** returned to the board with focus, and
  Board saved no link.

## Not verified here

- Interactive dashboard keyboard and click-to-jump in a dedicated Board terminal
- Linux and Windows publishes
- a tagged GitHub release updates the Homebrew tap
- cmux: Board has no cmux adapter ([ADR-0028](../decisions/0028-cmux-deferred.md))

Ghostty scripting needs macOS Automation permission the first time Board
talks to Ghostty.

Native AOT publish on this Mac needed Homebrew OpenSSL on the linker path:

```sh
export LIBRARY_PATH="/opt/homebrew/opt/openssl@3/lib:/opt/homebrew/lib"
dotnet publish board.cs -o artifacts/osx-arm64
```
