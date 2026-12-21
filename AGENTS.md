# Agent Board

Read this file before you change the repository.

## Version

The version is in `VERSION`. It stays below 1.0.0 until the operator asks
for 1.0.0.

The first version came from the commit count on `main`. At 60 commits the
version was 0.6.0. The minor number is the commit count divided by 10. The
patch number is the remainder. The current version is 0.7.5.

When you change the product, bump the version in the same change:

- Increase the patch number by 1.
- If the patch number is 9, increase the minor number by 1 and set the
  patch number to 0.
- Write the new version in `VERSION`.
- Write the same version in `README.md`.
- Write the same version in `src/Version.cs`.

Do not bump the version for a change that only edits notes and does not
change Board.

## Other agents

Other agents can edit this repository at the same time. Check `git status`
before you edit a shared file. Do not overwrite another agent's uncommitted
work.

## Commits

Commit only when the operator asks. Push only when the operator asks.
