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
| [plan-001](plan-001-dashboard-layout.md) | Dashboard layout | Draft |
| [plan-002](plan-002-repo-and-executable.md) | Repo and executable skeleton | Draft |
| [plan-003](plan-003-reporting-protocol.md) | Reporting protocol v1 | Draft |
| [plan-004](plan-004-local-store.md) | Local store | Draft |
| [plan-005](plan-005-sessions-and-attention.md) | Sessions and attention | Draft |
| [plan-006](plan-006-cli.md) | CLI | Draft |
| [plan-007](plan-007-mcp.md) | MCP reporting server | Draft |
| [plan-008](plan-008-client-hooks.md) | Client hooks | Draft |
| [plan-009](plan-009-dashboard.md) | Dashboard | Draft |
| [plan-010](plan-010-ghostty-navigation.md) | Ghostty navigation | Draft |
| [plan-011](plan-011-client-setup.md) | Client setup | Draft |
| [plan-012](plan-012-acceptance-tests.md) | Acceptance tests | Draft |
| [plan-013](plan-013-native-publish.md) | Native publish | Draft |
| [plan-014](plan-014-later-hosts-and-roadmap.md) | Later hosts and roadmap | Draft |

## Suggested order

002 → 003 → 004 → 005 → 006 → 007 → 008 → 009 → 010 → 011 → 012 → 013

Plan 001 is the layout contract for plan 009. Plan 014 waits until the
current requirements work on this Mac.

## Decisions

- Reconstruct from [requirements.md](../requirements.md) only.
- File-based `board.cs` with `#:include` for the other source files.
- No Aspire.
- First verified target: macOS Apple silicon + Ghostty.
- First dashboard launch: cards + stable.
- Stable mode shows the Needs You strip for now.

## Source

The requirements mention `protocol.md`, `setup.md`, and `verification.md`.
This rebuild writes those docs from the requirements.
