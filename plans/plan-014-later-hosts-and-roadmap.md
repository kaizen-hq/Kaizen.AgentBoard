# Plan 014 — Later hosts and roadmap

**Status:** Draft  
**Date:** December 20, 2026  
**Depends on:** plan-013

These items are outside the first implementation slice.

## Support model

Treat these as three separate capabilities:

- **Reporting:** receive explicit status updates over MCP. The existing stdio
  MCP server is the shared path for clients that support local MCP.
- **Lifecycle tracking:** automatically learn when a chat or agent turn starts,
  needs input, or ends. MCP alone does not guarantee these events; use client
  hooks or an editor extension where available.
- **Navigation:** open or focus the exact terminal pane or editor thread. This
  requires a stable client-specific identity and a host adapter. Reporting
  support does not imply navigation support.

The current `Navigation` implementation is Ghostty-only and returns no panes
off macOS. Keep host-specific discovery and focus behind adapters rather than
adding more Ghostty-specific branches. Persist the host and verified native
destination ID with each linked session. Never guess when a destination is
ambiguous or stale.

## Later hosts and clients

- **cmux:** Add a direct adapter using cmux's CLI or socket API to discover and
  focus a workspace/surface. Do not route through standalone Ghostty just
  because cmux uses Ghostty technology. Validate the saved surface identity
  before focusing. Not installed or verified on this Mac. See the
  [cmux CLI/API](https://github.com/manaflow-ai/cmux).
- **Windows Terminal:** Add Windows publish, setup, and dashboard coverage.
  Its documented CLI can target a window, focus a tab by index, and move focus
  between panes. The unresolved work is mapping a Board session to the correct
  live tab/pane reliably; do not assume that a pane index remains stable. See
  [Windows Terminal command-line arguments](https://learn.microsoft.com/en-us/windows/terminal/command-line-arguments).
  [Plan 021](plan-021-windows-and-windows-terminal.md) lists the Windows and
  Windows Terminal needs in detail.
- **VS Code:** Add setup for its MCP configuration and verify that separate
  agent chats receive stable session IDs. VS Code agent mode supports MCP.
  MCP reporting can be the first slice; automatic lifecycle events and a jump
  to the exact chat likely need a VS Code extension. See
  [VS Code MCP setup](https://code.visualstudio.com/docs/agent-customization/mcp-servers).
- **Zed:** Add setup for its MCP configuration and test session identity for
  Zed Agent and external agents. Zed supports MCP for both paths. MCP reporting
  can be the first slice; automatic lifecycle events and exact-thread focus
  need a Zed-specific integration if the client exposes the required APIs.
  See [Zed MCP docs](https://zed.dev/docs/ai/mcp).
- **ChatGPT desktop:** Investigate packaging `board mcp` as a local MCP app
  for the desktop-only plugin route. This could provide explicit reporting,
  but generic hook callbacks and a stable way to focus a particular ChatGPT
  thread are not established. OpenAI's current docs distinguish local desktop
  apps from remote MCP connections; validate packaging and availability before
  committing to this route. See
  [Plugins in ChatGPT](https://help.openai.com/en/articles/20001256-plugins-in-chatgpt)
  and [custom MCP servers](https://help.openai.com/en/articles/12584461-connecting-custom-mcp-servers-in-chatgpt).

## Suggested order

1. Define the host adapter and destination identity contract.
2. Add cmux discovery/focus, since cmux has a scriptable local API.
3. Add MCP-only reporting setup for VS Code and Zed, then test session IDs.
4. Investigate Windows Terminal session-to-pane matching and implement it only
   if the mapping can be verified safely.
5. Prototype ChatGPT desktop local MCP packaging; treat lifecycle tracking and
   thread navigation as separate follow-up work.

For each host, acceptance should report the three capabilities independently:
MCP reporting, automatic lifecycle tracking, and navigation. Include duplicate,
stale, and unknown destinations in the navigation checks. Do not mark a host
fully supported just because its MCP tools connect.

## Requirements roadmap, out of current scope

- Additional terminals and clients
- Expandable subagent trees
- History and search
- Inactivity detection
- Desktop alerts
- Replies from Board
- Remote agents

Do not start these until the current requirements work on macOS Ghostty.
