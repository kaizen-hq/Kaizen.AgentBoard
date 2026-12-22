# Agent Board

Agent Board lets one person dedicate a terminal to monitoring multiple
agents on the same computer.

The product page is [kaizen.io/products](https://www.kaizen.io/products/).

![Agent Board showing a 3×4 card grid](docs/board.png)

This project uses the MIT license. See [LICENSE](LICENSE).

## Install a Mac release

The first release is for macOS on Apple silicon.

```sh
brew install kaizen-hq/tap/board
```

Or install from the GitHub release zip:

1. Download `board-<version>-osx-arm64.zip` and `SHA256SUMS` from the GitHub release. `<version>` is the release version.
2. Check the zip: `shasum -a 256 -c SHA256SUMS`.
3. Unzip it. Keep every file from the zip in the same folder.
4. Put that folder on `PATH`, or call `board` by its full path.
5. Run `board --version`. It prints that release version.
6. Preview client setup, then apply it:

```sh
board setup grok
board setup grok --apply
```

Use `claude` or `codex` in place of `grok` for those clients. Setup writes
the absolute path of this `board` executable. See [setup](docs/setup.md).

The zip includes the Hex1b library and the Homebrew libraries that this
build links. macOS may block an unsigned download. If it does, allow
`board` in Privacy & Security.

## Install a Windows release

The Windows release is for 64-bit Windows.

1. Download `board-<version>-win-x64.zip` and `SHA256SUMS` from the GitHub release. `<version>` is the release version.
2. Check the zip. `SHA256SUMS` holds the lowercase SHA256 and the file name:

```powershell
Get-FileHash .\board-<version>-win-x64.zip -Algorithm SHA256
```

3. Unzip it. Keep every file from the zip in the same folder: `board.exe`, `conpty.dll`, `hex1bpty.exe`, and `OpenConsole.exe`.
4. Put that folder on `PATH`, or call `board.exe` by its full path.
5. Run `board.exe --version`. It prints that release version.
6. Preview client setup, then apply it:

```powershell
board.exe setup grok
board.exe setup grok --apply
```

Use `claude` or `codex` in place of `grok` for those clients. Setup writes
the absolute path of this `board.exe`. See [setup](docs/setup.md).

Windows may show a SmartScreen prompt because the zip is unsigned.

## Version

The version is in [VERSION](VERSION). It stays below 1.0.0 until the
operator asks for 1.0.0.

The first version came from the commit count on `main`. At 60 commits the
version was 0.6.0. The minor number is the commit count divided by 10. The
patch number is the remainder. The current version is the text in
[VERSION](VERSION).

When you change the product, bump the version in the same change:

- Increase the patch number by 1.
- If the patch number is 9, increase the minor number by 1 and set the
  patch number to 0.
- Write the new version in `VERSION`.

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

From a source checkout, `board.cs` is the program.

On macOS:

```sh
dotnet board.cs
dotnet board.cs -- --help
./board.cs --help
```

On Windows, from the repo root in PowerShell:

```powershell
dotnet board.cs
dotnet board.cs -- --help
dotnet board.cs -- --version
dotnet board.cs -- list
```

`dotnet board.cs` with no arguments opens the dashboard. It stays open
only while the terminal is attached. A pipe or a redirect prints a
snapshot and exits.

An installed Mac release is on `PATH`:

```sh
board --help
```

An installed Windows release is `board.exe` from the zip above. From a
source checkout, `dotnet board.cs` is the way to run it before that zip
is installed.

Set `BOARD_HOME` to an absolute path to isolate the local store.

To report a problem, run `board doctor`. It writes one zip, prints what
it captured, and prints the zip's full path.

## Docs

- [Requirements](requirements.md)
- [Protocol](docs/protocol.md)
- [Setup](docs/setup.md)
- [Verification](docs/verification.md)
- [Plans](plans/README.md)
