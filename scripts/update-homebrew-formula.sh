#!/bin/sh
set -eu

if [ "$#" -ne 3 ]; then
  echo "usage: scripts/update-homebrew-formula.sh VERSION SHA256 FORMULA" >&2
  exit 1
fi

version=$1
sha=$2
formula=$3

echo "$version" | grep -Eq '^[0-9]+\.[0-9]+\.[0-9]+$' || {
  echo "bad version: $version" >&2
  exit 1
}
echo "$sha" | grep -Eq '^[0-9a-f]{64}$' || {
  echo "bad sha256: $sha" >&2
  exit 1
}
if [ ! -f "$formula" ]; then
  echo "formula not found: $formula" >&2
  exit 1
fi

url="https://github.com/kaizen-hq/Kaizen.AgentBoard/releases/download/v${version}/board-${version}-osx-arm64.zip"
tmp=$(mktemp)
trap 'rm -f "$tmp"' EXIT

awk -v url="$url" -v sha="$sha" '
  BEGIN { saw_url = 0; saw_sha = 0 }
  /^  url "/ {
    print "  url \"" url "\""
    saw_url = 1
    next
  }
  /^  sha256 "/ {
    print "  sha256 \"" sha "\""
    saw_sha = 1
    next
  }
  { print }
  END {
    if (!saw_url || !saw_sha) {
      print "formula is missing url or sha256" > "/dev/stderr"
      exit 1
    }
  }
' "$formula" > "$tmp"

mv "$tmp" "$formula"
trap - EXIT
