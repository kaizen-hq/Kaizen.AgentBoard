# Plan 024 — GitHub release builds

**Status:** Draft  
**Date:** December 22, 2026  
**Depends on:** plan-013

Plan 013 ships a Native AOT `board` for each OS and CPU. It says a later
plan can add the GitHub Actions matrix. Releases today are built on local
machines and uploaded by hand. This plan moves that build to GitHub.

A version bump does not release Board. The operator chooses one commit,
tags it, and GitHub builds that tag and puts the files on the Releases
page.

This plan does not authorize the workflow until the operator asks to
build it.

## Current state

- `VERSION` names the version in the tagged commit.
- Mac releases are packed on this Mac with `scripts/pack-osx-arm64.sh`.
- Linux releases are packed in Docker on this Mac.
- Windows releases are packed on the Windows machine.
- A GitHub Release is created by hand and given the zip files and
  `SHA256SUMS`.
- The Homebrew tap is updated by hand after the Mac zip is published.
- Native AOT does not cross-compile cleanly. Each OS builds on its own
  runner.

## Release rule

- Not every version is released. A commit may bump `VERSION` and stay
  unreleased.
- A release starts only when the operator tags a commit for release.
- The tag is `v` plus the version in that commit's `VERSION` file, for
  example `v0.8.2`.
- The tag names the commit to build. GitHub builds that commit, not
  whatever `main` is later.
- If the tag and `VERSION` disagree, the workflow fails and publishes
  nothing.
- Pushing `main` does not create a release.

## What GitHub builds

On the tagged commit, build and test:

- macOS on Apple silicon
- Linux ARM64
- Linux x64
- Windows x64, after that target is part of the release

Each job runs the tests, packs the same zip the local scripts pack, and
keeps the Hex1b files beside the executable.

When every required job succeeds, create or update the GitHub Release
for that tag. Upload the zip files and one `SHA256SUMS`.

If a job fails, do not publish a partial release.

## What stays manual

- Choosing the commit and pushing the tag.
- The Homebrew formula update, until a later change automates it.
- Signing and notarization.

## Done when

- A tag `v{version}` on a chosen commit starts the build.
- The Releases page for that tag has the zip files and `SHA256SUMS`
  built by GitHub.
- A version bump with no tag creates no release.
- A tag whose version does not match `VERSION` publishes nothing.
- The local pack scripts remain available for a machine that must build
  without GitHub.

## Out of scope

- Releasing every commit on `main`
- winget, Scoop, and Linux packages
- Code signing
