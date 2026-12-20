# Agent Board

Version 0.6.0

Agent Board lets one person dedicate a terminal to monitoring multiple
agents on the same computer.

This project uses the MIT license. See [LICENSE](LICENSE).

## Version

The version is in [VERSION](VERSION). It stays below 1.0.0 until the
operator asks for 1.0.0.

The first version came from the commit count on `main`. At 60 commits the
version is 0.6.0. The minor number is the commit count divided by 10. The
patch number is the remainder.

When you change the product, bump the version in the same change:

- Increase the patch number by 1.
- If the patch number is 9, increase the minor number by 1 and set the
  patch number to 0.
- Write the new version in `VERSION`.
- Write the same version in this file.

Do not bump the version for a change that only edits notes and does not
change Board.

## Build from source

Requires .NET SDK 11.0.101.

```sh
dotnet build board.cs
export LIBRARY_PATH="/opt/homebrew/opt/openssl@3/lib:/opt/homebrew/lib"
dotnet publish board.cs -o artifacts/osx-arm64
```

Keep `libhex1binterop.dylib` beside the published `board` executable for
interactive use. See [verification](docs/verification.md).

## Run

```sh
dotnet board.cs -- --help
./board.cs --help
board --help
```

Set `BOARD_HOME` to an absolute path to isolate the local store.

## Docs

- [Requirements](requirements.md)
- [Protocol](docs/protocol.md)
- [Setup](docs/setup.md)
- [Verification](docs/verification.md)
- [Plans](plans/README.md)
