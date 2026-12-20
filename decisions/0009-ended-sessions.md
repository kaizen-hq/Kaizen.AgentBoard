# ADR-0009: Ended sessions leave the board; their history stays

**Status:** Accepted  
**Date:** 2026-12-19

## Context

Ended sessions filled the board. Claude sessions that crashed never
sent an end event.

## Decision

- An ENDED session is hidden from the live board and `board list`.
  `board list --all` still shows it. Its events stay in the store.
- A Claude card ends when its live session file under `~/.claude` is
  gone, after a 30-second grace period.

## Consequences

- The store grows until the user removes events (ADR-0024).
- A session that reports again comes back, to its old slot if free.

## Sources

- commit `6266aa5`
- commit `1b9c9f1`
- commit `1a1092e`
