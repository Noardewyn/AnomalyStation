#!/usr/bin/env bash
# Rebuilds native/luau/{win-x64/luau.dll,linux-x64/libluau.so}: Luau's VM and compiler with an extern "C" API, for the
# admin Lua editor. Fetches the pinned Luau release (MIT, github.com/luau-lang/luau), checks its hash, and builds it:
# on Windows with CMake and Visual Studio (CMakeLists.txt here), on Linux with g++ (build-linux.sh here; from Windows it
# runs in WSL). Usage: tools/luau/build.sh [win|linux|both] (default: what this machine can build).
set -euo pipefail

VERSION=0.749
SHA256=ba0305786382ea428a79cf6db3a89fef7ae56e129e188cd7d0d791949c21f031
HERE="$(cd "$(dirname "$0")" && pwd)"
ROOT="$(cd "$HERE/../.." && pwd)"
# outside the repository: MSBuild would pick up the repository's Directory.Build files for the CMake projects
WORK="${LUAU_WORK:-${TMPDIR:-/tmp}/anomaly-luau}"
TARGET="${1:-}"

mkdir -p "$WORK"
ARCHIVE="$WORK/luau-$VERSION.tar.gz"
if [ ! -f "$ARCHIVE" ]; then
    curl -sSL -o "$ARCHIVE" "https://github.com/luau-lang/luau/archive/refs/tags/$VERSION.tar.gz"
fi
echo "$SHA256  $ARCHIVE" | sha256sum -c -
rm -rf "$WORK/luau-$VERSION"
tar xzf "$ARCHIVE" -C "$WORK"
SRC="$WORK/luau-$VERSION"

windows=false
case "$(uname -s)" in MINGW*|MSYS*|CYGWIN*) windows=true ;; esac
[ -z "$TARGET" ] && { $windows && TARGET=both || TARGET=linux; }

if [ "$TARGET" = win ] || [ "$TARGET" = both ]; then
    cmake -S "$HERE" -B "$WORK/build-win" -G "Visual Studio 17 2022" -A x64 -DLUAU_SOURCE="$SRC"
    cmake --build "$WORK/build-win" --config Release -j 4
    mkdir -p "$ROOT/native/luau/win-x64"
    cp "$WORK/build-win/Release/luau.dll" "$ROOT/native/luau/win-x64/luau.dll"
fi

if [ "$TARGET" = linux ] || [ "$TARGET" = both ]; then
    if $windows; then
        # Ubuntu 24.04 in WSL: the library then needs glibc 2.38 or newer
        to_wsl() { echo "/mnt/$(echo "${1:0:1}" | tr A-Z a-z)${1:2}"; }
        MSYS_NO_PATHCONV=1 wsl -d Ubuntu -- bash "$(to_wsl "$(cygpath -m "$HERE")")/build-linux.sh" \
            "$(to_wsl "$(cygpath -m "$SRC")")" "$(to_wsl "$(cygpath -m "$WORK/build-linux")")"
    else
        bash "$HERE/build-linux.sh" "$SRC" "$WORK/build-linux"
    fi
    mkdir -p "$ROOT/native/luau/linux-x64"
    cp "$WORK/build-linux/libluau.so" "$ROOT/native/luau/linux-x64/libluau.so"
fi
cp "$SRC/LICENSE.txt" "$ROOT/native/luau/LICENSE.txt"
