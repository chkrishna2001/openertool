#!/usr/bin/env bash
# Point the Homebrew, Scoop and winget files at a published release: scripts/update-packages.sh 1.2.3
set -euo pipefail
cd "$(dirname "$0")/.."
VERSION=${1:?usage: update-packages.sh <version>}
SUMS=$(curl -fsSL "https://github.com/chkrishna2001/openertool/releases/download/v$VERSION/SHA256SUMS" | tr -d '\r')
OLD=$(sed -n 's/^ *version "\(.*\)"$/\1/p' Formula/opener.rb)

hash_of() {
  local h
  h=$(awk -v n="$1" '$2 == n { print $1 }' <<<"$SUMS")
  [[ $h =~ ^[0-9a-f]{64}$ ]] || { echo "No checksum for $1" >&2; exit 1; }
  echo "$h"
}

# Each hash sits on the line after the URL (Homebrew, Scoop, winget) naming its archive.
set_hashes() {
  local file=$1 name
  shift
  for name in "$@"; do
    local new
    new=$(hash_of "$name")
    [[ $file == *winget* ]] && new=${new^^}
    sed -i "/$name/{n;s/[0-9a-fA-F]\{64\}/$new/}" "$file"
  done
}

sed -i "s/${OLD//./\\.}/$VERSION/g" Formula/opener.rb bucket/opener.json packaging/winget/*.yaml
set_hashes Formula/opener.rb opener-{darwin,linux}-{arm64,x64}.tar.gz
set_hashes bucket/opener.json opener-windows-{x64,arm64}.zip
set_hashes packaging/winget/chkrishna2001.Opener.installer.yaml opener-windows-{x64,arm64}.zip
