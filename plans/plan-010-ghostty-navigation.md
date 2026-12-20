# Plan 010 — Ghostty navigation

**Status:** Done  
**Date:** December 19, 2026  
**Depends on:** plan-009

Jump focuses an existing pane. Board never types into an agent's terminal,
approves a tool, or answers a question.

## Scope for this plan

macOS Ghostty is the first verified host. Ghostty 1.4.0 is installed.
cmux is plan-014. Other hosts keep manual navigation hints.

## Discovery

- **L** and **J** rescan Ghostty panes when they need a destination
- Use process and terminal metadata
- Choosing a pane in the picker is enough; there is no `board discover`
  command

## Jump

- Prefer a valid saved link or registration
- Recheck device, foreground process, process start time, and terminal ID
- For a Codex thread without a usable Ghostty destination, try a unique live
  thread ID, then an exact unique leading conversation name
- Reject conflicting IDs and ambiguous matches
- If Board cannot verify a unique target, **J** opens the pane picker
- Report focus success only after confirmation
- CLI jump declines a stale destination and leaves the request open
- Dashboard **J** opens the picker when jump cannot focus a unique pane

## Linking

- **L** links an open reporting session without moving focus
- The Jump picker links and focuses
- Browse live panes by window, tab, title, and device
- **Enter** confirms a new link
- **Esc** cancels, **U** removes a saved link, **R** refreshes
- An ended Codex session can jump once to a live pane without reopening or
  saving a new link

## Done when

- Discovery finds Ghostty splits on this Mac
- Jump focuses the verified pane
- Ambiguous titles ask the operator to choose
- Cancelling preserves focus
- Ghostty scripting may need macOS Automation access; document that prompt
