# Plan 013 — Native publish

**Status:** Draft  
**Date:** December 19, 2026  
**Depends on:** plan-002, plan-012

Ship `board` as a Native AOT executable, one binary per OS and CPU.

## First target

**Decision:** macOS Apple silicon + Ghostty first.

## Later targets

- Linux ARM64 and x64
- Windows `board.exe` after packaging and terminal behavior are verified

## Build notes

- Publish Native AOT per RID
- Keep the matching Hex1b native library beside the executable
- Build each OS on a native runner; Native AOT does not cross-compile cleanly
- Linux builds need a glibc floor old enough for the intended distros
- Consider `InvariantGlobalization` if locale formatting is unused

## Release path

From the December 19 publishing discussion: GitHub Releases as the source of
truth, then Homebrew, winget, Scoop, NuGet `dotnet tool`, and Linux packages.
Signing and notarization come after the first local native build works.

## Done when

- `osx-arm64` publish runs `board --help` and opens the dashboard
- The Hex1b native library loads beside the published binary
- A later plan can add the GitHub Actions matrix
