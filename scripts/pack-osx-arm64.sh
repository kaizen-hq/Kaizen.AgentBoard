#!/bin/zsh
set -euo pipefail

root=$(cd "$(dirname "$0")/.." && pwd)
version=$(tr -d '[:space:]' < "$root/VERSION")
out="$root/artifacts/release"
stage="$out/board-$version-osx-arm64"
zipname="board-$version-osx-arm64.zip"

export LIBRARY_PATH="/opt/homebrew/opt/openssl@3/lib:/opt/homebrew/lib${LIBRARY_PATH:+:$LIBRARY_PATH}"

rm -rf "$stage"
mkdir -p "$stage"

dotnet publish "$root/board.cs" -o "$stage"
rm -rf "$stage/board.dSYM"

bundle_homebrew_libs() {
  local file=$1
  local dep name src
  otool -L "$file" | awk 'NR>1 {print $1}' | while read -r dep; do
    case "$dep" in
      /opt/homebrew/*)
        name=$(basename "$dep")
        src=$dep
        if [[ ! -f "$stage/$name" ]]; then
          cp -f "$src" "$stage/$name"
          chmod u+w "$stage/$name"
          install_name_tool -id "@loader_path/$name" "$stage/$name"
          bundle_homebrew_libs "$stage/$name"
        fi
        install_name_tool -change "$dep" "@loader_path/$name" "$file"
        ;;
      @rpath/*)
        name=$(basename "$dep")
        if [[ -f "$stage/$name" ]]; then
          install_name_tool -change "$dep" "@loader_path/$name" "$file"
        fi
        ;;
    esac
  done
}

bundle_homebrew_libs "$stage/board"
for lib in "$stage"/*.dylib; do
  bundle_homebrew_libs "$lib"
done
install_name_tool -id "@loader_path/libhex1binterop.dylib" "$stage/libhex1binterop.dylib"

if otool -L "$stage/board" "$stage"/*.dylib | grep -Eq '/opt/homebrew/|@rpath/'; then
  echo "release still has a non-local library path" >&2
  otool -L "$stage/board" "$stage"/*.dylib >&2
  exit 1
fi

codesign --force --sign - "$stage/board" "$stage"/*.dylib
xattr -cr "$stage"

(
  cd "$out"
  rm -f "$zipname" SHA256SUMS
  zip -r -X "$zipname" "$(basename "$stage")"
  shasum -a 256 "$zipname" > SHA256SUMS
)

echo "$out/$zipname"
