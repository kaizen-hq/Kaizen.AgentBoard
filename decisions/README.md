# Decisions

Architecture and product decisions for Agent Board, one file each.

- `requirements.md` describes current behavior. These records give the
  reasons. `plans/` keeps the history of the work.
- Files are named `NNNN-short-slug.md`. Numbers only go up.
- A decision that replaces another says **Supersedes ADR-NNNN**. The old
  record gets the status **Superseded by ADR-NNNN** and keeps its text.
- ADR-0002 to ADR-0026 were written on December 20, 2026 from the plans,
  the commits and the session history.

| ADR | Decision | Status | Date |
| --- | --- | --- | --- |
| [ADR-0001](0001-record-decisions.md) | Record decisions as ADRs; keep plans as history | Accepted | 2026-12-20 |
| [ADR-0002](0002-rebuild-from-requirements.md) | Rebuild Board from the requirements document only | Accepted | 2026-12-19 |
| [ADR-0003](0003-file-based-app.md) | A file-based `board.cs` app with included source files | Accepted | 2026-12-19 |
| [ADR-0004](0004-local-only-writers.md) | Local only: each Board process writes its own reports | Accepted | 2026-12-19 |
| [ADR-0005](0005-one-event-protocol.md) | One versioned event protocol for scripts, hooks and MCP | Accepted | 2026-12-19 |
| [ADR-0006](0006-session-identity.md) | Opaque session IDs; MCP reports bind to the calling client session | Accepted | 2026-12-19 |
| [ADR-0007](0007-privacy.md) | Keep only recognized fields; read no transcripts or terminal contents | Accepted | 2026-12-19 |
| [ADR-0008](0008-states-and-ready.md) | One primary state per card; READY for twenty minutes, then IDLE | Accepted | 2026-12-19 |
| [ADR-0009](0009-ended-sessions.md) | Ended sessions leave the board; their history stays | Accepted | 2026-12-19 |
| [ADR-0010](0010-twelve-slots.md) | Twelve stable slots, an overflow list, place and defrag | Accepted | 2026-12-19 |
| [ADR-0011](0011-cards-stable-default.md) | Cards in stable mode by default; no Needs You strip | Accepted | 2026-12-19 |
| [ADR-0012](0012-navigation.md) | Jump focuses an existing pane and never types into it | Accepted | 2026-12-19 |
| [ADR-0013](0013-mac-ghostty-first.md) | macOS on Apple silicon with Ghostty first | Accepted | 2026-12-19 |
| [ADR-0014](0014-native-aot.md) | Publish Native AOT executables; link Homebrew libraries on this Mac | Accepted | 2026-12-19 |
| [ADR-0015](0015-hex1b.md) | Hex1b for the terminal UI | Accepted | 2026-12-19 |
| [ADR-0016](0016-local-model-coach.md) | A local model coach, on a branch until verified | Proposed | 2026-12-20 |
| [ADR-0017](0017-boot-splash.md) | A boot splash chosen by a unanimous vote of three agent builds | Accepted | 2026-12-20 |
| [ADR-0018](0018-logo-cell-shape.md) | Size the logo from the real terminal cell | Accepted | 2026-12-20 |
| [ADR-0019](0019-ndjson-store.md) | One NDJSON file for each session, with a locked append | Accepted | 2026-12-20 |
| [ADR-0020](0020-replay-cache.md) | Read only new lines, and replay at most every 250 ms | Accepted | 2026-12-20 |
| [ADR-0021](0021-subagents-end.md) | A stopped subagent ends at once | Accepted | 2026-12-20 |
| [ADR-0022](0022-placed-slots-survive.md) | A placed slot survives while its session has no stored events | Accepted | 2026-12-20 |
| [ADR-0023](0023-card-grid.md) | Balanced card grids that fill the screen and scroll, never shrink | Card size superseded by ADR-0027 | 2026-12-20 |
| [ADR-0024](0024-manual-prune.md) | Prune removes events only when the operator asks | Proposed | 2026-12-20 |
| [ADR-0025](0025-dev-workflow.md) | Build in worktrees, commit when asked, stay local | Accepted | 2026-12-20 |
| [ADR-0026](0026-ste-style.md) | Write documents in Simplified Technical English | Accepted | 2026-12-19 |
| [ADR-0027](0027-grid-fits-first.md) | A requested grid fits the window before it scrolls | Accepted | 2026-12-20 |
| [ADR-0028](0028-cmux-deferred.md) | cmux acceptance waits for the cmux adapter | Accepted | 2026-12-20 |
| [ADR-0029](0029-subagents-have-no-pane.md) | A subagent card shows its parent, and J and L do nothing on it | Accepted | 2026-12-20 |
| [ADR-0030](0030-setup-stable-homebrew-path.md) | Setup writes the stable Homebrew link | Accepted | 2026-12-20 |
| [ADR-0031](0031-question-tools.md) | A question tool shows QUESTION until the operator answers | Accepted | 2026-12-20 |
| [ADR-0032](0032-grok-owns-its-mcp-session.md) | A Grok agent owns its MCP session | Accepted | 2026-12-20 |
| [ADR-0033](0033-screen-identity.md) | Each screen has its own layout identity | Accepted | 2026-12-20 |
| [ADR-0034](0034-claude-mcp-user-config.md) | Claude setup writes the MCP server to ~/.claude.json | Accepted | 2026-12-20 |
| [ADR-0035](0035-doctor-package.md) | board doctor packs one zip for an investigation | Accepted | 2026-12-20 |
| [ADR-0036](0036-doctor-checks-and-setup-repair.md) | Doctor finds failing hooks, and setup repairs them | Accepted | 2026-12-20 |
| [ADR-0037](0037-codex-auto-review-mark.md) | Read Codex's approval reviewer from the conversation file | Accepted | 2026-12-21 |
| [ADR-0038](0038-stale-unslot-and-memory-agents.md) | STALE after thirty quiet minutes; X unslots; memory agents stay off the slots | Accepted | 2026-12-22 |
| [ADR-0039](0039-subagents-start-in-the-list.md) | A subagent starts in the list | Accepted | 2026-12-26 |
| [ADR-0040](0040-overflow-list-columns.md) | The overflow list fills columns to the right | Accepted | 2026-12-26 |
| [ADR-0041](0041-header-cpu-and-memory.md) | The header shows system CPU and memory | Accepted | 2026-12-26 |
| [ADR-0042](0042-release-updates-homebrew-tap.md) | A tagged release updates the Homebrew tap | Accepted | 2026-12-26 |
