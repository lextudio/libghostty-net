#!/usr/bin/env bash
# Stages libghostty-vt and the Unix PTY helper in artifacts/native/<rid>: build-ghostty.sh <rid>...
#
# Every file comes from the official release of libghostty-vt that native/ghostty/SHA256SUMS names, unchanged except for
# the browser (native/ghostty/browser.patch). That list
# is the release's own; its signature was checked when it was added (BUILDING.md). Windows: the DLL of the release.
# Linux, macOS and Android have no shared library there and are built from its source, from any host: Zig brings the
# system libraries of Linux and macOS, Android needs the NDK (ANDROID_NDK_HOME). The browser gets a static library that
# the build of a .NET program links into its runtime; the .wasm files of the release are modules of their own. iOS: the
# static library of the release, which becomes part of the application.
# Needs: Zig 0.17.0 (on PATH or in ZIG), curl, tar, unzip.
set -euo pipefail

root="$(cd "$(dirname "$0")/.." && pwd)"
sums="$root/native/ghostty/SHA256SUMS"
version="$(sed -n 's/.*  libghostty-vt-\([0-9.]*\)\.tar\.gz$/\1/p' "$sums")"
work="$root/artifacts/ghostty-$version"
zig="${ZIG:-zig}"
jobs="${GHOSTTY_BUILD_JOBS:-}"

fetch() { # <file of the release>: downloads it once and checks it
  local file="$work/download/$1" expected actual
  mkdir -p "$work/download"
  [[ -f "$file" ]] || { curl --fail --location --silent --show-error --retry 3 "https://release.files.ghostty.org/libghostty-vt/$version/$1" --output "$file.part" && mv "$file.part" "$file"; }
  expected="$(awk -v name="$1" '$2 == name { print $1 }' "$sums")"
  actual="$( (sha256sum "$file" 2>/dev/null || shasum -a 256 "$file") | cut -d' ' -f1)"
  [[ -n "$expected" && "$expected" == "$actual" ]] || { echo "$1 does not match native/ghostty/SHA256SUMS." >&2; rm -f "$file"; exit 1; }
}

source_tree() {
  [[ "$("$zig" version)" == 0.17.0 ]] || { echo "libghostty-vt $version is built with Zig 0.17.0." >&2; exit 1; }
  [[ -f "$work/ready" ]] && return
  fetch "libghostty-vt-$version.tar.gz"
  fetch "libghostty-vt-$version-deps.tar.gz"
  rm -rf "$work/source" "$work/deps"
  mkdir -p "$work/source" "$work/deps"
  tar -xzf "$work/download/libghostty-vt-$version.tar.gz" -C "$work/source" --strip-components 1
  tar -xzf "$work/download/libghostty-vt-$version-deps.tar.gz" -C "$work/deps" --strip-components 1
  touch "$work/ready"
}

windows() { # <rid> <architecture in the file name>
  fetch "ghostty-vt-$version-$2-windows-gnu.zip"
  unzip -o -q -j "$work/download/ghostty-vt-$version-$2-windows-gnu.zip" '*/bin/ghostty-vt.dll' -d "$root/artifacts/native/$1"
}

ios() { # <rid>
  fetch "ghostty-vt-$version.xcframework.zip"
  local zip="$work/download/ghostty-vt-$version.xcframework.zip" libraries
  # The folder of a platform has one library, whose name comes from the steps of Ghostty's build.
  libraries="$(unzip -Z1 "$zip" | grep '/ios-arm64/.*\.a$' || true)"
  [[ -n "$libraries" && "$libraries" != *$'\n'* ]] || { echo "Not one library for iOS devices in the xcframework:" >&2; unzip -Z1 "$zip" | grep '\.a$' >&2; exit 1; }
  unzip -p "$zip" "$libraries" > "$root/artifacts/native/$1/libghostty-vt.a"
}

build() { # <rid> <Zig target> <library file> <PTY helper file> <compiler of the helper>...
  local rid="$1" target="$2" library="$3" helper="$4" output="$root/artifacts/native/$1"
  shift 4
  source_tree
  # The build asks git for a version: it must not find this repository, whose tags are not Ghostty's.
  (cd "$work/source" && GIT_CEILING_DIRECTORIES="$work" "$zig" build -Demit-lib-vt -Dtarget="$target" -Dcpu=baseline -Doptimize=safe -Dstrip=true \
    --system "$work/deps" --cache-dir "$work/cache-$rid" --prefix "$work/$rid" ${jobs:+-j"$jobs"})
  cp -L "$work/$rid/lib/$library" "$output/$library" # the installed name is a link
  "$@" -O2 -fPIC -shared "$root/native/unix-pty-helper.c" -o "$output/$helper"
}

android() { # <rid> <architecture>
  : "${ANDROID_NDK_HOME:?The Android libraries need the NDK.}"
  local compiler
  compiler="$(echo "$ANDROID_NDK_HOME"/toolchains/llvm/prebuilt/*/bin/clang)"
  # Devices with memory pages of 16 KB load only libraries aligned to them.
  build "$1" "$2-linux-android" libghostty-vt.so libmuxer-pty.so "$compiler" --target="$2-linux-android24" -Wl,-z,max-page-size=16384 -s
}

browser() { # <rid>
  local source="$work/source-$1"
  source_tree
  rm -rf "$source"
  cp -R "$work/source" "$source"
  patch -d "$source" -p1 --fuzz=0 < "$root/native/ghostty/browser.patch"
  # Small, because a page downloads it.
  (cd "$source" && GIT_CEILING_DIRECTORIES="$work" "$zig" build -Demit-lib-vt -Dtarget=wasm32-freestanding -Doptimize=small \
    --system "$work/deps" --cache-dir "$work/cache-$1" --prefix "$work/$1" ${jobs:+-j"$jobs"})
  cp "$work/$1/lib/libghostty-vt.a" "$root/artifacts/native/$1/libghostty-vt.a"
}

[[ $# -gt 0 ]] || { echo "usage: build-ghostty.sh <rid>..." >&2; exit 2; }
for rid in "$@"; do
  mkdir -p "$root/artifacts/native/$rid"
  case "$rid" in
    win-x64) windows "$rid" x86_64 ;;
    win-arm64) windows "$rid" aarch64 ;;
    # The oldest glibc that .NET 10 runs on.
    linux-x64) build "$rid" x86_64-linux-gnu.2.27 libghostty-vt.so libmuxer-pty.so "$zig" cc -target x86_64-linux-gnu.2.27 -s -lutil ;;
    linux-arm64) build "$rid" aarch64-linux-gnu.2.27 libghostty-vt.so libmuxer-pty.so "$zig" cc -target aarch64-linux-gnu.2.27 -s -lutil ;;
    osx-arm64) build "$rid" aarch64-macos.11.0 libghostty-vt.dylib libmuxer-pty.dylib "$zig" cc -target aarch64-macos.11.0 ;;
    android-arm64) android "$rid" aarch64 ;;
    android-x64) android "$rid" x86_64 ;;
    ios-arm64) ios "$rid" ;;
    browser-wasm) browser "$rid" ;;
    *) echo "Unknown runtime: $rid" >&2; exit 2 ;;
  esac
  echo "$rid:"
  ls -l "$root/artifacts/native/$rid"
done
