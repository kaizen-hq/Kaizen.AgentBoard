# Plan 009 — Dashboard

**Status:** Partial  
**Date:** December 19, 2026  
**Depends on:** plan-001, plan-005, plan-006

Implement the live Hex1b dashboard. Layout follows
[plan-001](plan-001-dashboard-layout.md).

## Decisions already made

- First launch is cards + stable
- **V** toggles cards and list
- **M** toggles stable and missions
- Cards in stable mode keep slot positions; state is color and text
- List view uses mission-station lines
- Stable mode leaves each card in its slot; the card shows the state

## Behavior

- Interactive `board` opens the dashboard
- Empty board explains how to connect a client or send a first report
- Refresh as reports arrive and periodically rescan
- Show session, attention, working, and review counts as space allows
- Preserve selection by session
- A click jumps to the session displayed on that card or row
- Enter still opens Details
- Details show task, project, latest report, progress, questions,
  recommendations, permissions, identifiers, update time, and navigation
- Codex conversation name comes from the local session index by exact thread
  ID and picks up `/rename` without a restart
- Readable labels with or without color
- Restore terminal input and display settings on exit

## Keys

Keep the requirements keys, plus the layout toggles:

- Arrows select a card or row
- Digit keys select by slot, including slots above 9
- Enter / Esc for Details
- Click, **J**, Space, `board jump <slot>`
- **P** place the selected agent in a slot
- **D** defrag
- **L** link the selected slot to a Ghostty pane
- **V** cards/list
- **M** stable/missions
- **Q** or Ctrl+C exits

## Done when

- First launch shows cards in slot order
- A blocking question updates that card in place in stable mode
- **M** regroups the same sessions into mission sections
- Narrow terminals still show slot, status, and name
