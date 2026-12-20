# Plan 001 — Dashboard layout

**Status:** Done  
**Date:** December 19, 2026

Agent Board opens as a live terminal dashboard. Two independent toggles
choose the layout:

- **Cards** or **list**
- **Stable** or **missions**

The look can be playful, even a little game-like, as long as who needs a
decision stays obvious. First launch is cards + stable.

## Constraints from the requirements

- One primary state per row or card.
- Show slot, status, name, client, question or summary, progress, and age.
- Readable with or without color. Adapt to narrow terminals.
- Existing keys stay reserved: arrows, Enter, Esc, J, Space, 1–9, N, D, L, Q.
- Jump focuses an existing pane. Board never types into an agent terminal.
- CLI snapshots still report the current sessions. Dashboard layout does not
  change stored slots.

## Operator color

- Default layout: cards.
- Also provide a list view.
- The layout should be fun and may border on game-like.
- The operator can toggle stable versus missions, and cards versus list.
- First launch is cards + stable.
- Stable mode leaves each card in its slot. The card itself shows the state.

## Two axes

**Stable** keeps every session in slot order. Slot 1 stays first. A state
change updates that card or row in place.

**Missions** groups by section, in this order: Needs You, Working, Ready for
Review, Other Sessions, Ended. Within Needs You, sort blocked, then
approvals, questions, and failures. Ties break by slot.

**Cards** draw each session as a station card with a status banner, name,
client, mission line, progress, and age.

**List** draws each session as a compact mission-station line: lamp, slot,
status, name, client, mission line, progress, and age.

That yields four layouts:

| | Stable | Missions |
| --- | --- | --- |
| Cards | Slot-ordered cards | Sectioned cards |
| List | Slot-ordered station lines | Sectioned station lines |

**Decision:** first launch is **cards + stable**. The dashboard remembers
the last pair for the next launch.

## State treatment

Color reinforces the label. The label remains when color is off.

| State | Treatment |
| --- | --- |
| BLOCKED | Strong border or lamp, BLOCKED label, question text |
| QUESTION | Distinct border or lamp, QUESTION label, question text |
| APPROVAL | Distinct border or lamp, APPROVAL label, permission text |
| FAILED | Distinct border or lamp, FAILED label, failure summary |
| READY | Distinct border or lamp, READY label, completion summary |
| WORKING | Quiet treatment, WORKING label, progress meter |
| DETECTED / IDLE | Dim, DETECTED or IDLE label |
| ENDED | Dim, ENDED label |

The header keeps the live counts: need you, working, ready. Arrow keys
move the selection across every live card. Digit keys select by slot.
**J** jumps.

**Decision:** stable mode does not show a Needs You strip. Each card
already shows its state, and the header keeps the need-you count.

In **missions** mode, Needs You is the first section.

## Toggles

- **V** switches cards and list.
- **M** switches stable and missions.
- **G** changes the card grid: auto, or 1, 2, 3, 4, 6 or 12 columns
  ([plan-018](plan-018-card-grid.md)).
- Selection stays on the same session when either toggle changes.
- **L** stays reserved for linking a Ghostty pane.

## Publishing note

The intended ship shape is a C# Native AOT TUI: one self-contained native
binary per OS and CPU. Packaging details belong in a later plan.
