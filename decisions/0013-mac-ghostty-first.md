# ADR-0013: macOS on Apple silicon with Ghostty first

**Status:** Accepted  
**Date:** 2026-12-19

## Context

The operator works on an M3 Max Mac in Ghostty. Each terminal host
needs its own focus code.

## Decision

- The first verified target is macOS on Apple silicon with Ghostty.
- Other hosts (cmux, Linux, Windows) keep the dashboard and manual
  navigation until their own plan (plan-014).

## Consequences

- Ghostty discovery and focus use macOS scripting, which can need
  Automation access.

## Sources

- [plans/plan-013-native-publish.md](../plans/plan-013-native-publish.md)
- [plans/README.md](../plans/README.md)
- [plans/plan-014-later-hosts-and-roadmap.md](../plans/plan-014-later-hosts-and-roadmap.md)
