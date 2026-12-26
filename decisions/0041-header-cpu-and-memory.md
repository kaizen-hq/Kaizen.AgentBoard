# ADR-0041: The header shows system CPU and memory

**Status:** Accepted  
**Date:** 2026-12-26

## Context

The operator asked for the current CPU on the far right of the header,
updated periodically, and then asked for memory as well.

## Decision

- The dashboard header and the help header show system CPU and memory
  on the far right.
- The values refresh about once a second.
- CPU is the busy share of the machine since the previous sample.
- Memory is used memory over total memory.
- A narrow header hides the pair so the left sections stay readable.

## Consequences

- The operator can see machine load without leaving Board.
- The first CPU sample can show `--` until a second sample exists.

## Sources

- operator request, December 26, 2026
