# Plans

Work in this repo is tracked as numbered plans. Numbers only go up.

## Numbering

- Files are named `plan-NNN-short-slug.md`.
- The first plan is `plan-001`.
- `NNN` is zero-padded to three digits and increases by one for each new plan.
- Never reuse, skip backward, or renumber an existing plan.
- After `plan-999`, continue with `plan-1000`.

## Index

| Plan | Title | Status |
| --- | --- | --- |
| [plan-001](plan-001-dashboard-layout.md) | Dashboard layout | Done |
| [plan-002](plan-002-repo-and-executable.md) | Repo and executable skeleton | Done |
| [plan-003](plan-003-reporting-protocol.md) | Reporting protocol v1 | Done |
| [plan-004](plan-004-local-store.md) | Local store | Done |
| [plan-005](plan-005-sessions-and-attention.md) | Sessions and attention | Done |
| [plan-006](plan-006-cli.md) | CLI | Done |
| [plan-007](plan-007-mcp.md) | MCP reporting server | Done |
| [plan-008](plan-008-client-hooks.md) | Client hooks | Done |
| [plan-009](plan-009-dashboard.md) | Dashboard | Done |
| [plan-010](plan-010-ghostty-navigation.md) | Ghostty navigation | Done |
| [plan-011](plan-011-client-setup.md) | Client setup | Done |
| [plan-012](plan-012-acceptance-tests.md) | Acceptance tests | Done (cmux row moved to plan-014, ADR-0028) |
| [plan-013](plan-013-native-publish.md) | Native publish | Done |
| [plan-014](plan-014-later-hosts-and-roadmap.md) | Later hosts and roadmap | Draft |
| [plan-015](plan-015-local-model-coach.md) | Local model coach | Branch `board-coach` |
| [plan-016](plan-016-ndjson-event-store.md) | NDJSON event store | Done |
| [plan-017](plan-017-board-prune.md) | Board prune | Draft |
| [plan-018](plan-018-card-grid.md) | Card grid | Done |
| [plan-019](plan-019-grid-fits-first.md) | Grid fits first | Done |
| [plan-020](plan-020-agent-connection-exploration.md) | Explore agent connection capabilities | Draft |
| [plan-021](plan-021-windows-and-windows-terminal.md) | Windows and Windows Terminal | Draft |
| [plan-022](plan-022-powerful-features-and-shareable-data.md) | Balance powerful features with shareable data | Draft |
| [plan-023](plan-023-subagent-slots.md) | Subagents and card slots | Draft |
| [plan-024](plan-024-github-release-builds.md) | GitHub release builds | Draft |

## Suggested order

002 → 003 → 004 → 005 → 006 → 007 → 008 → 009 → 010 → 011 → 012 → 013

Plan 001 is the layout contract for plan 009. Plan 014 waits until the
current requirements work on this Mac.

## Decisions

Decisions are recorded as ADRs in [decisions/](../decisions/README.md).
`requirements.md` describes current behavior. A plan is not edited after
its work is done.

## Source

The requirements mention `protocol.md`, `setup.md`, and `verification.md`.
This rebuild writes those docs from the requirements.
