# Verification

**Date:** December 19, 2026  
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
- a ready session becomes idle after five quiet minutes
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
- Claude, Grok, and Codex setup preview writes nothing
- applying setup twice keeps existing handlers and MCP servers
- headless dashboard capture shows stable cards and each card's state
- a headless click selects the displayed empty slot, and Enter still opens Details
- Esc cancels place mode
- a thirteenth live session waits in overflow, and defrag packs twelve slots
- idle and working cards keep the same height
- jump declines a stale Ghostty destination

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

## Not verified here

- Interactive dashboard keyboard and click-to-jump in a dedicated Board terminal
- Linux and Windows publishes
- cmux
- Two live Ghostty panes whose titles both match one session

Ghostty scripting needs macOS Automation permission the first time Board
talks to Ghostty.

Native AOT publish on this Mac needed Homebrew OpenSSL on the linker path:

```sh
export LIBRARY_PATH="/opt/homebrew/opt/openssl@3/lib:/opt/homebrew/lib"
dotnet publish board.cs -o artifacts/osx-arm64
```
