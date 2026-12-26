# ADR-0042: A tagged release updates the Homebrew tap

**Status:** Accepted  
**Date:** 2026-12-26

## Context

Plan 024 builds a tagged release on GitHub. The Homebrew formula update
stayed manual. After v0.8.7, `brew update` still offered 0.8.6 until the
tap was updated by hand.

## Decision

- After the GitHub Release is published, the release workflow updates
  `Formula/board.rb` in `kaizen-hq/homebrew-tap`.
- The formula URL and sha256 name the Mac zip from that release.
- The tap commit message is `Update board to {version}.`
- The workflow uses a token that can write the tap.
- Signing and notarization stay manual.

## Consequences

- `brew update` can see the new Board version after a tagged release.
- A missing tap token fails the tap job. The GitHub Release stays
  published, and a rerun of the failed job can finish the tap update.

## Sources

- operator request, December 26, 2026
