# ADR-0025: Build in worktrees, commit when asked, stay local

**Status:** Accepted  
**Date:** 2026-12-20

## Context

Several agents work in this repository at the same time. A build in the
main folder changed the runfile build that the live board used.

## Decision

- Build and test in a git worktree or a scratch folder, not in the main
  folder.
- Commit only when the operator asks. Push only when the operator asks.
- Merge to main by fast-forward from a rebased branch. Remove the branch
  and worktree after the merge.
- Publish the executable only after tests pass (ADR-0014).

## Consequences

- Other agents' uncommitted work in the main folder is never mixed into
  a commit.

## Sources

- session history, December 19–20, 2026
