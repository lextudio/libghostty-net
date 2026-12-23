#!/usr/bin/env bash
# Runs the tests of the terminal in the WebAssembly runtime of .NET, under Node: test-browser.sh [dotnet]
# Needs: artifacts/native/browser-wasm (build-ghostty.sh), Node, .NET 11 with the workload wasm-tools.
set -euo pipefail

root="$(cd "$(dirname "$0")/.." && pwd)"
dotnet="${1:-dotnet}"
project="$root/tests/LibGhostty.Net.BrowserTests"
output="$root/artifacts/browser-tests"

rm -rf "$output"
"$dotnet" publish "$project/LibGhostty.Net.BrowserTests.csproj" --configuration Release --output "$output" -p:PublishTrimmed=false
node "$output/wwwroot/main.mjs"
