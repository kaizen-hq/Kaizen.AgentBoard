# Plan 021 — Windows and Windows Terminal

**Status:** Draft  
**Date:** December 20, 2026  
**Depends on:** plan-013, plan-014

This plan lists the work that Board needs before it can run on Windows.
It covers Windows in general first. It then covers Windows Terminal.

Plan 014 already names Windows Terminal as a later host. This plan is
the detailed Windows slice of that work. Do not start the code until
the operator asks.

## Current state

- The verified target is macOS on Apple silicon with Ghostty
  ([ADR-0013](../decisions/0013-mac-ghostty-first.md)).
- `requirements.md` lists Windows as a planned `board.exe` target.
  Packaging, terminal behavior, and focus are unverified.
- The store already chooses `%LOCALAPPDATA%\board` on Windows.
- `Navigation` returns no panes when the OS is not macOS.
- Jump and the pane picker talk only to Ghostty through `osascript`.
- Setup and session names read `HOME`, then fall back to the user
  profile.
- Store file restriction is a no-op on Windows.
- Cell size uses `ioctl` on macOS and Linux. On Windows it keeps the
  default 2.0 shape.
- The Mac release ships `board` and `libhex1binterop.dylib`. Windows
  needs its own Hex1b runtime files. Those files are unverified.
- This Mac cannot publish or test a Windows build. Native AOT needs a
  native Windows runner.

## Support model

Use the three capabilities from plan 014. Report each one on its own.

| Capability | Windows need |
| --- | --- |
| Reporting | `board mcp` and `board emit` run on Windows. |
| Lifecycle tracking | Grok, Claude, and Codex hooks call `board.exe`. |
| Navigation | Board finds and focuses a Windows Terminal pane, or it tells the operator to switch by hand. |

A working dashboard does not mean that jump works. MCP reporting does
not mean that hooks work.

## Windows in general

These items must work in any Windows console host that Board supports.
Windows Terminal is one of those hosts. The first hosts to prove are
Windows Terminal, and then the classic console window if the operator
still uses it.

### Machine and toolchain

- Use a Windows 11 machine, or a Windows runner, with the pinned .NET
  SDK.
- Build `win-x64` first. Add `win-arm64` only on a native ARM64 runner.
- Do not cross-compile Native AOT from this Mac.
- Record the Windows version, Terminal version, and SDK version in
  `docs/verification.md`.

### Publish `board.exe`

- Publish Native AOT for the Windows RID.
- Name the executable `board.exe`.
- Keep every Hex1b runtime file that the Windows publish needs beside
  `board.exe`. Confirm the file names on a real Windows publish. Do not
  assume the Mac `.dylib` name.
- Run `board.exe --version`, `board.exe --help`, and `board.exe list`
  from a folder that is not the source tree.
- Open the dashboard in a real console. Confirm keys, mouse, resize,
  color, and the splash.
- Confirm that a redirected `board.exe` prints a snapshot and exits.

### Local store

- Keep the default store at `%LOCALAPPDATA%\board`.
- Keep `BOARD_HOME` as an absolute path for an isolated store.
- Give store files and directories an owner-only ACL. The current
  `Restrict` method returns without a change on Windows.
- Confirm that two processes can append NDJSON events without a torn
  line. `FileShare.None` must give an exclusive lock on Windows.
- Confirm that `board prune`, when it exists, uses the same store.

### Paths and home directory

- Setup and session-name lookup must find the user profile when `HOME`
  is unset. Windows often has `USERPROFILE` and no `HOME`.
- Confirm the client files on Windows:
  - Grok: `%USERPROFILE%\.grok\hooks\board.json` and
    `%USERPROFILE%\.grok\config.toml`
  - Claude: `%USERPROFILE%\.claude\settings.json`
  - Codex: `%USERPROFILE%\.codex\hooks.json` and
    `%USERPROFILE%\.codex\config.toml`
- Write the absolute path of `board.exe` into hooks and MCP config.
  Quote the path when it contains spaces.
- Keep `board setup <client>` as a preview. Only `--apply` writes.

### Clients

- Install or confirm Grok Build, Claude Code, and Codex CLI on the
  Windows machine.
- Apply setup for each client.
- Start a new client process and confirm that a live session appears
  on the board.
- Confirm check-in, status, question, approval, ready, and idle.
- Confirm that a hook failure still lets the client continue.

### Dashboard and input

- Confirm Hex1b keyboard and mouse input in the chosen host.
- Confirm that Escape, slot keys, and the footer work.
- Confirm that a narrow or short window still shows the requested grid
  or a usable fallback.
- Confirm the logo path. If Windows Terminal cannot draw the Kitty
  image, keep the text fallback and record that limit.
- Read the real cell size on Windows if the host reports pixel size.
  Until then, keep the default shape and check that the logo is usable.

### Process and session life

- Detect an ended client process without Unix signals.
- Keep the current rule: a missing process ends the card after the
  grace period.
- Do not read terminal contents or conversation transcripts.

### Tests

- Run `Board.Tests` on Windows.
- Replace Unix-only test assumptions where a test opens a TTY, a
  Unix file mode, or `osascript`.
- Keep Mac tests green.

### Package and install

- Ship a zip named `board-<version>-win-x64.zip`.
- Put `board.exe` and the required Hex1b files in one folder.
- Add `SHA256SUMS`.
- Document PATH install and the SmartScreen prompt for an unsigned
  download.
- Leave winget and Scoop until the zip works on a real machine.
- Code signing can follow the first working zip.

## Windows Terminal in particular

Windows Terminal is the target host for jump. Other Windows consoles
keep the dashboard and manual navigation.

### What Windows Terminal already documents

The `wt` command line can:

- send a command to a window with `--window`
- focus a tab by index with `focus-tab`
- move focus between panes with `move-focus`

Those indexes and directions are not a stable pane identity. A tab
index changes when the operator reorders or closes tabs. A pane index
changes when the operator splits or closes panes. Board must not save
a tab index or a pane index as the destination.

The public `wt` help does not list panes, and it does not focus a pane
by a stable id. Discovery and focus need another verified method.

### Discovery

Find a method that can list live Windows Terminal windows, tabs, and
panes for the current user. Candidates to prove on a real machine:

- the Windows Terminal process tree and window handles
- UI Automation names and titles
- a documented Terminal protocol, if the installed Terminal exposes one
- environment values that Terminal writes into a pane, such as
  `WT_SESSION`, if hooks can record them without reading pane text

Record which method works. If no method can name a live pane, Windows
Terminal stays on manual navigation.

Each discovered pane needs:

- a host name, `windows-terminal`
- a window identity that survives a Board restart
- a pane identity that survives a Board restart
- the pane title, in memory only
- the pane process id, when the host can give it

Do not copy titles into the store.

### Session to pane match

Use the same match order as Ghostty, after the Windows identities
exist:

1. A saved link, if that pane is still live and still matches the
   session.
2. A unique live session id or thread id in the pane title.
3. A unique conversation name in the pane title.

If two panes match, open the picker. If no pane matches, leave the
request open and tell the operator to switch by hand.

A subagent still has no pane of its own
([ADR-0029](../decisions/0029-subagents-have-no-pane.md)).

### Focus

- Focus the matched window, then the matched tab, then the matched
  pane.
- Confirm the focus after the jump. If the live pane is gone, decline
  the jump and keep the request open.
- Never type into the agent pane.
- Never guess when the destination is stale or ambiguous.

### Dashboard in Windows Terminal

- Run the Board dashboard in its own Windows Terminal tab or pane.
- Confirm that jump leaves the Board pane and returns when the
  operator comes back.
- Confirm splits: two agent panes in one tab, and two tabs in one
  window.
- Confirm that a reused pane does not keep a stale saved link.

### Manual fallback

If discovery or focus is not safe, Windows Terminal still gets:

- the live dashboard
- cards, jump keys, and the picker
- a clear hint to switch to the agent pane by hand

Do not mark Windows Terminal navigation as supported until a live
check proves discovery, match, focus, stale decline, and ambiguous
choice.

## Suggested order

1. Get a Windows machine or runner with the pinned SDK.
2. Publish `board.exe` and open the dashboard in Windows Terminal.
3. Fix store ACL, home-directory lookup, and setup paths.
4. Apply client setup and prove reporting plus hooks.
5. Run the test suite on Windows.
6. Ship the Windows zip on a GitHub release.
7. Investigate Windows Terminal discovery and a stable pane identity.
8. Add jump only if that identity can be verified. Otherwise keep
   manual navigation and record the limit.

## Done when

- `board.exe --version` prints the current version on Windows.
- The dashboard opens in Windows Terminal and accepts keys.
- The store lives under `%LOCALAPPDATA%\board` with owner-only access.
- `board setup grok --apply`, and the same for Claude and Codex, writes
  a working hook and MCP command.
- A live Grok, Claude, or Codex session appears on the board.
- `Board.Tests` passes on Windows.
- A GitHub release contains the Windows zip and `SHA256SUMS`.
- `docs/verification.md` records the Windows machine, Terminal version,
  and the checks that ran.
- Windows Terminal jump is either verified, or the docs say that
  navigation is manual.

## Out of scope

- winget and Scoop, until the zip works
- Windows code signing, until the first zip works
- Linux packages
- cmux, VS Code, Zed, and ChatGPT desktop
- Reading pane text to identify a session
