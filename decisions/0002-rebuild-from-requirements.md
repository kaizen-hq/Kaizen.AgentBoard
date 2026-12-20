# ADR-0002: Rebuild Board from the requirements document only

**Status:** Accepted  
**Date:** 2026-12-19

## Context

The repository started from `requirements.md`, which describes the
current behavior of an earlier Board. The earlier source and its docs
(`protocol.md`, `setup.md`, `verification.md`) were not available.

## Decision

- Reconstruct Board from `requirements.md` only.
- Write the missing docs from the requirements, under `docs/`.
- Track the work as numbered plans in `plans/`. Plan numbers only go up.

## Consequences

- Some requirement rows point to tests that do not exist here
  (for example `tests/codex_smoke.py`).
- Acceptance tests are rebuilt as C# tests in `tests/Board.Tests`.

## Sources

- commit `99a8e2e`
- [plans/plan-002-repo-and-executable.md](../plans/plan-002-repo-and-executable.md)
