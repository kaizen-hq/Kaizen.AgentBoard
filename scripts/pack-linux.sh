#!/bin/sh
set -eu

rid=${1:-}
case "$rid" in
  linux-arm64|linux-x64) ;;
  *)
    echo "usage: scripts/pack-linux.sh linux-arm64|linux-x64" >&2
    exit 1
    ;;
esac

root=$(CDPATH= cd -- "$(dirname "$0")/.." && pwd)
version=$(tr -d '[:space:]' < "$root/VERSION")
out="$root/artifacts/release"
stage="$out/board-$version-$rid"
zipname="board-$version-$rid.zip"

rm -rf "$stage"
mkdir -p "$stage"

dotnet publish "$root/board.cs" -c Release -r "$rid" -o "$stage"
rm -f "$stage/board.dbg" "$stage/board.pdb"
chmod +x "$stage/board"

(
  cd "$out"
  rm -f "$zipname"
  zip -r -X "$zipname" "$(basename "$stage")"
)

echo "$out/$zipname"
