# ADR-0001: Record decisions as ADRs; keep plans as history

**Status:** Accepted  
**Date:** 2026-12-20

## Context

Decisions were spread over plans, commit messages and a short list in
`plans/README.md`. Later work changed earlier plans, so a plan no longer
showed what was planned at its time.

## Decision

- Record each architecture or product decision as an ADR in this folder.
- The ADRs 0002–0026 were written on December 20, 2026 from the plans,
  the commits and the session history. Their dates are the dates of the
  original decisions.
- `requirements.md` is the one living description of current behavior.
  Update it when behavior changes.
- Do not edit a plan after its work is done. A later plan and a new ADR
  record a change. Only the plan in progress and the plan index change.
- A new ADR that replaces an old one says "Supersedes". The old ADR gets
  the status "Superseded by ADR-NNNN" and keeps its text.

## Consequences

- A reader finds the current rules in `requirements.md`, the reasons in
  `decisions/`, and the history in `plans/`.
- Some plan text is out of date on purpose.

## Sources

- [plans/README.md](../plans/README.md)
- [plans/plan-001-dashboard-layout.md](../plans/plan-001-dashboard-layout.md)
- [plans/plan-004-local-store.md](../plans/plan-004-local-store.md)
