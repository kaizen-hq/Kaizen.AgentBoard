# ADR-0040: The overflow list fills columns to the right

**Status:** Accepted  
**Date:** 2026-12-26

## Context

Subagents and other unslotted sessions sit in an OVERFLOW list under
the cards. That list grew as one column and scrolled as soon as it
reached the footer. The operator asked the list to use the empty
space to the right before it scrolls.

## Decision

- The overflow list fills one column down to the footer.
- The next items open a new column to the right.
- When the columns fill the width, more items continue below.
- The board can then scroll.
- Cards keep every row on screen when that is possible. Auto cards
  may shrink toward the floor to leave the overflow band.

## Consequences

- A long list of subagents stays visible beside itself.
- A very long list still scrolls.

## Sources

- operator request, December 26, 2026
- [ADR-0010](0010-twelve-slots.md)
