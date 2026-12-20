# ADR-0003: A file-based `board.cs` app with included source files

**Status:** Accepted  
**Date:** 2026-12-19

## Context

The first build used an SDK project under `src/` with a solution file.
.NET 11 file-based apps can include other source files and still publish
with Native AOT.

## Decision

- `board.cs` is the entry point. It lists every other file with an
  explicit `#:include src/<file>.cs` line.
- No `.csproj` for the app. Tests are a normal test project.
- No Aspire.

## Consequences

- `dotnet board.cs` runs Board from source. A new source file needs a
  new `#:include` line.
- A build in the main folder rebuilds the cached runfile build that a
  running board can use (see ADR-0025).

## Sources

- commit `286e9a0`
- commit `2eee67a`
- commit `0a0e081`
- [plans/README.md](../plans/README.md)
