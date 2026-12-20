# ADR-0014: Publish Native AOT executables; link Homebrew libraries on this Mac

**Status:** Accepted  
**Date:** 2026-12-19

## Context

Hooks start a new Board process for each event, so start time matters.
On this Mac, the Homebrew .NET links OpenSSL, Brotli and zstd, and the
linker did not search `/opt/homebrew/lib`.

## Decision

- Publish a Native AOT executable for each OS and CPU, on a native
  runner. Keep `libhex1binterop.dylib` beside it.
- Client settings call the published executable by absolute path:
  `artifacts/osx-arm64/board`.
- On this Mac, publish with `LIBRARY_PATH=/opt/homebrew/lib`.
- Publish into a scratch folder, test it, then copy it beside the live
  executable and rename it into place.

## Consequences

- A hook starts in milliseconds.
- The executable needs the Homebrew OpenSSL, Brotli and zstd libraries.
- Running hooks never see a half-written executable.

## Sources

- [plans/plan-013-native-publish.md](../plans/plan-013-native-publish.md)
- [README.md](../README.md)
