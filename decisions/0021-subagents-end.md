# ADR-0021: A stopped subagent ends at once

**Status:** Accepted  
**Date:** 2026-12-20

## Context

Claude subagents send only `subagent.stopped`. Each stopped subagent
took a READY card for 5 minutes. Commit 23bdc8f had made a stopped
subagent show READY (`review`).

## Decision

- When a subagent of another session stops, end it. It takes no card.
- A `subagent.stopped` event for a normal session still means READY.

## Consequences

- The parent card carries the work. Subagent details stay in the store.
- Changes the behavior from 23bdc8f.

## Sources

- commit `0c11976`
- commit `23bdc8f`
