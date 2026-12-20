# ADR-0017: A boot splash chosen by a unanimous vote of three agent builds

**Status:** Accepted  
**Date:** 2026-12-20

## Context

The operator asked for a splash. Three agents (Claude, Codex, Grok)
designed concepts; the operator chose a mix: the self test of concept A
in the rest of concept C. Each agent then built it in its own worktree.

## Decision

- The three agents compared the builds and voted unanimously for the
  Claude build, which was merged.
- The splash: the Kaizen logo, AGENT BOARD typed one letter at a time,
  a self test, the agents as high-score lines, then each line turns into
  its card in place, and the splash scrolls up into the live board.
- The header bar appears only when the cards reach the top.
- Any key skips. `BOARD_SPLASH=0` turns it off.
- The splash reads the store once, and draws every 40 ms.

## Consequences

- The concept pages stay in the repository root as HTML.
- Codex merged its build before the vote; the vote result was merged
  over it.

## Sources

- commit `22786f1`
- commit `01770ba`
- commit `27d2755`
- commit `0e568df`
- commit `f1c7e07`
- commit `771656d`
- commit `eb52b6f`
- commit `4bf1a40`
