# ADR-0010: Twelve stable slots, an overflow list, place and defrag

**Status:** Accepted  
**Date:** 2026-12-19

## Context

The operator remembers where an agent is by its position. Nine slots
were not enough.

## Decision

- Twelve slots. Keys 1–9, 0, - and = select slots 1–12.
- A live session keeps its slot across reorders, reconnects and
  restarts. A new session takes the lowest empty slot.
- A thirteenth live session waits in an OVERFLOW list under the cards.
- **P** places or swaps the selected session into a slot. **D** packs
  live sessions into the first slots.

## Consequences

- Slots are stored apart from events (`slots/slots.json`).
- See ADR-0022 for slots of sessions with no stored events.

## Sources

- commit `292a51f`
- commit `c93fe63`
- commit `85249d7`
- commit `7899642`
