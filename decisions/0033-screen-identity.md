# ADR-0033: Each screen has its own layout identity

**Status:** Accepted  
**Date:** 2026-12-20

## Context

Hex1b matches layout nodes by position when the widget tree changes. The
help page, the pane picker, Details and the board shared root and body
positions. After help or Details closed, the card panel kept the old
screen's smaller layout. Only part of the first card row showed, for
example after Enter and Esc. Commit 43683b9 hid the help case by chance,
because its help root was `Padding`. Commit eeb6308 made the root a
`VStack` again, and the bug came back.

## Decision

- Board names the current screen: splash, cards, list, Details, help or
  picker.
- When the screen changes, the root widget switches between two equal
  wrappers: `Padding(0, 0)` and a `ThemePanel` that changes nothing. A
  new root type makes Hex1b build a fresh tree. Frames within one screen
  keep the same root type and reuse their nodes as before.
- Hex1b's `StatePanel` gives identity by key, but in Hex1b 0.176 it hides
  its contents from mouse hit-testing. Cards must stay clickable, so
  Board does not use it.
- The `BOARD_UI_KEYS` capture step sends a comma list of keys, so tests
  can leave each screen and count the cards.

## Consequences

- Layout changes to one screen cannot cut off another screen. The help
  page's root type no longer matters.
- A test checks help, Details, the list and the picker.
- A new screen must get a name in `Build`.
