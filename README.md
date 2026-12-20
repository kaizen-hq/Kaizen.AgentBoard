# Agent Board

Agent Board lets one person dedicate a terminal to monitoring multiple
agents on the same computer.

## Build from source

Requires .NET SDK 11.0.101.

```sh
dotnet build Board.slnx
dotnet publish src/Board.csproj -c Release -r osx-arm64 --self-contained -o artifacts/osx-arm64
```

Keep `libhex1binterop.dylib` beside the published `board` executable for
interactive use.

## Run

```sh
board
board --help
board emit < event.json
board list
board list --json
```

Set `BOARD_HOME` to an absolute path to isolate the local store.

## Docs

- [Requirements](requirements.md)
- [Protocol](docs/protocol.md)
- [Setup](docs/setup.md)
- [Plans](plans/README.md)
