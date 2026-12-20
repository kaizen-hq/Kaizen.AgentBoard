# Plan 010 — Ghostty navigation

**Status:** Partial  
**Date:** December 19, 2026  
**Depends on:** plan-009

Jump focuses an existing pane. Board never types into an agent's terminal,
approves a tool, or answers a question.

## Scope for this plan

macOS Ghostty is the first verified host. Ghostty 1.4.0 is installed.
cmux is plan-014. Other hosts keep manual navigation hints.

## Discovery

- **D** or `board discover` finds supported foreground jobs across windows,
  tabs, and splits
- Use process and terminal metadata
- Rescan after starting new agents
- A verified registration for the same job can take over a detected slot

## Jump

- Prefer a valid saved link or registration
- Recheck device, foreground process, process start time, and terminal ID
- For a Codex thread without a usable Ghostty destination, try a unique live
  thread ID, then an exact unique leading conversation name
- Reject conflicting IDs and ambiguous matches
- If Board cannot verify a unique target, offer a choice or explain manual
  switching
- Report focus success only after confirmation
- A stale destination is declined and the request stays open

## Linking

- **L** links an open reporting session without moving focus
- The Jump picker links and focuses
- Browse live panes by window, tab, title, and device
- **Enter** confirms a new link
- **Esc** cancels, **U** removes a saved link, **R** refreshes
- **S** lets the operator visit a pane and return to confirm
- An ended Codex session can jump once to a live pane without reopening or
  saving a new link

## Temporary grouping

When a detected Codex job and an unbound reporting thread could be
duplicates, group only a unique live-title match. Count the conversation
once. Restore a separate row if the match is lost. Stored slots, links, and
CLI snapshots stay intact.

## Done when

- Discovery finds Ghostty splits on this Mac
- Jump focuses the verified pane
- Ambiguous titles ask the operator to choose
- Cancelling preserves focus
- Ghostty scripting may need macOS Automation access; document that prompt
