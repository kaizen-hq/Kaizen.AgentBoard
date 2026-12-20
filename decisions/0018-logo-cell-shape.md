# ADR-0018: Size the logo from the real terminal cell

**Status:** Accepted  
**Date:** 2026-12-20

## Context

Hex1b assumes a 10 × 20 pixel cell. Ghostty cells on this Mac are about
15.7 × 34 pixels, so the logo looked squished.

## Decision

- Read the cell size with `TIOCGWINSZ` (`src/TerminalCell.cs`) and size
  the logo width from it. Fall back to a shape of 2.0.
- On Apple arm64, call the variadic `ioctl` with the pointer on the
  stack.

## Consequences

- The logo keeps its shape in any terminal that reports pixel sizes.

## Sources

- commit `b1e896b`
