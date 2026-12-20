# ADR-0028: cmux acceptance waits for the cmux adapter

**Status:** Accepted  
**Date:** 2026-12-20

## Context

Plan-012 lists five acceptance rows. Row 4 has two halves: a terminal
job exits, or a cmux surface changes workspace. The plan allowed a
simulated cmux socket until plan-014. Board has no cmux code, so a test
of the cmux half has nothing to test. `requirements.md` also said that a
cmux adapter was tested against a simulated socket. That was not true.

## Decision

- Plan-012 is done without the cmux half of row 4.
- The cmux stale-destination check moves to plan-014. It is written with
  the cmux adapter.
- `requirements.md` says that Board does not support cmux and that cmux
  uses manual navigation.
- The Ghostty half of row 4 covers two cases: the pane closed, and a
  different process now runs in the pane.

## Consequences

- The acceptance table covers only behavior that Board has.
- Plan-014 must add the cmux check when it adds the adapter.

## Sources

- [plans/plan-012-acceptance-tests.md](../plans/plan-012-acceptance-tests.md)
- [plans/plan-014-later-hosts-and-roadmap.md](../plans/plan-014-later-hosts-and-roadmap.md)
