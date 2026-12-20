# ADR-0007: Keep only recognized fields; read no transcripts or terminal contents

**Status:** Accepted  
**Date:** 2026-12-19

## Context

Hooks see prompts, tool inputs and outputs. Terminal titles and
conversation names can hold private text.

## Decision

- Store only recognized fields. Discard raw hook payloads, prompts,
  tool inputs and tool outputs. Sanitize display text.
- Never read terminal contents or conversation transcripts.
- Keep live titles and inferred conversation names in memory only.
- Store files and folders are owner-only on Unix.

## Consequences

- A card cannot show what the agent typed, only what it reported.
- The store is easy to check with `grep` and `jq` for leaks
  (ADR-0019 keeps it plain text).

## Sources

- [requirements.md](../requirements.md) §6
- [plans/plan-004-local-store.md](../plans/plan-004-local-store.md)
