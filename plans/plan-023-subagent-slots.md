# Plan 023 — Subagents and card slots

**Status:** Draft  
**Date:** December 22, 2026  
**Depends on:** plan-009, ADR-0021, ADR-0029

A live subagent takes one of the twelve card slots. **J**, Space and
**L** do nothing on that card, because the subagent runs in its parent's
pane. The operator jumps from the parent card. This plan investigates
other ways to show a subagent without giving it a whole slot.

This plan is research. It does not authorize product code. Do not change
Board until the operator chooses an approach.

## Current behavior

- Board treats a session as a subagent when `parentSessionId` is set and
  differs from the session id.
- A live subagent gets the lowest free slot, the same as any other live
  session.
- The card shows `↳` before the name and `sub of <parent> · slot <n>`
  in place of the task.
- **J**, Space and **L** do nothing on a subagent card. The footer dims
  those keys.
- A stopped subagent ends at once and frees its slot. The parent stays
  open.
- Memory agents already stay in the list and take no slot. **X** can
  also send any card to the list.
- The roadmap names expandable subagent trees. That work is outside the
  current requirements.

## Why investigate

Twelve slots are for agents the operator watches and can jump to. A
subagent uses a slot and cannot be jumped to. Several subagents can
push a parent, or another agent, into OVERFLOW.

The operator still needs to see that a subagent is working, blocked, or
waiting for approval. Hiding subagents completely would hide that.

## Questions to answer

1. How many live subagents appear at once on this Mac, for Codex,
   Claude, and Grok?
2. Does a subagent ever need attention while the parent card does not
   show it?
3. Can the parent card show the child's state without a second slot?
4. If a subagent is blocked, should selecting the parent be enough to
   jump to the pane where the operator answers?
5. Should `board list` still print a subagent row when the card grid
   does not give it a slot?
6. What happens when the parent has no slot, has ended, or is itself a
   subagent?

Record the live counts and the attention cases before choosing a design.

## Alternatives to compare

Compare these. Do not implement them in this plan.

### A. List only

Give a subagent no slot. Show it in the list under the cards, the same
way a memory agent stays in the list. **J** on the parent still reaches
the pane.

Cost: a blocked subagent is easier to miss if the operator watches only
the cards.

### B. Parent card summary

Keep the subagent off the slots. On the parent card, show a short line
such as the child count, or the child state that needs attention most.
Details on the parent lists the children.

Cost: a short card may not have room for that line.

### C. Nested under the parent

Show children under the parent card or as an expandable tree. This is
the roadmap item. It needs a layout that still fits twelve parent slots.

Cost: the grid and the short-card layout both change.

### D. Keep the slot

Leave the current behavior. The operator can press **X** to move a
subagent to the list.

Cost: the default still spends a slot on a card that cannot jump.

## What to record

- Client, parent name, subagent name or type, and whether the child
  needed attention.
- Whether the parent card already showed that attention.
- Which alternative would have shown the same fact without a second
  slot.
- Any case where the operator needed to select the subagent itself.

Do not read conversation transcripts or terminal contents. Use the
board, hook events already in the store, and what the operator sees.

## Done when

- The live counts and attention cases are written down.
- Each alternative has a note on what the operator would see and what
  would be lost.
- The operator has chosen one alternative, or has said to keep the
  current slots.
- A later change can update `requirements.md` and the ADRs. This plan
  stays as the investigation record.

## Out of scope

- Changing slot assignment, the card grid, or jump
- Reading transcripts to invent a subagent tree
- Memory-agent rules, except as a comparison for list-only display
