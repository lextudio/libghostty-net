# Building LibGhostty.Net

This document covers building the managed library, native runtime assets, tests, and NuGet package. The user-facing API and package behavior are documented in [README.md](README.md).

## Prerequisites

- .NET 10 SDK.
- [`just`](https://just.systems/) for the repository build recipes.
- Zig 0.17.0, `curl`, `tar` and `unzip` for libghostty-vt.
- The Android NDK (`ANDROID_NDK_HOME`) for the Android libraries only.
- Docker for `just test_linux` only.
- .NET 11 with the workload `wasm-tools`, and Node, for `just test_browser` only.
- For the ConPTY host, on Windows: Visual Studio's C++ tools (including ARM64 targets), the Windows SDK, and the submodule: `git submodule update --init --recursive`.

## Build recipes

Run commands from the repository root. Native artifacts are written to `artifacts/native/<rid>/` and NuGet packages to `artifacts/packages/`.

| Command | Purpose |
| --- | --- |
| `just check` | Build the managed library in Release configuration. |
| `just test` | Build host native assets and run the managed/native tests for the current host. |
| `just ghostty <rid>...` | Stage libghostty-vt and the Unix PTY helper for `win-x64`, `win-arm64`, `linux-x64`, `linux-arm64`, `osx-arm64`, `android-arm64`, `android-x64`, `ios-arm64`, `browser-wasm`, from any host. |
| `just native_windows` | Stage the Windows assets, with the ConPTY host built from `native/windows-terminal`. |
| `just test_linux` | Build Linux x64 and ARM64 assets and run both Linux test suites in Docker. |
| `just test_macos` | Build the macOS assets and run the test suite on a macOS host. |
| `just test_browser` | Build the library for the browser and run the terminal tests in the WebAssembly runtime of .NET, under Node. |
| `just pack` | Build the managed project and create the NuGet package. |
| `just publish` | Build the package and publish it with configured NuGet credentials. |

## libghostty-vt

The library is the Ghostty project's own release, without changes except for the browser. `scripts/build-ghostty.sh` downloads it from `release.files.ghostty.org` and checks every file against `native/ghostty/SHA256SUMS`:

- Windows: the DLL of the release.
- iOS: the static library for devices in the xcframework of the release. The build of an application links it in: iOS loads no libraries that are not signed frameworks, and no Apple SDK is needed here. The linker drops what nothing calls, so `LibGhostty.Net.targets` names every function that `GhosttyNativeLibrary` loads; a test compares the two.
- Linux (glibc 2.27 or later), macOS (11 or later) and Android (API level 24 or later): the release has no shared library for these, so they are built from its source with the options in the script. No Apple SDK is needed.

Android has its own files because its C library is not glibc: the Linux ones do not load there. They are aligned to memory pages of 16 KB.

The browser gets a static library, `libghostty-vt.a`, that the build of a .NET program links into its runtime. The `.wasm` files of the release cannot be used for that: each is a module with a memory of its own. `native/ghostty/browser.patch` is applied to a copy of the source for this target only. Its main point is memory: Ghostty grows the memory of the module itself, but here the program's `malloc` owns it and would hand the same addresses out again.

### Take a newer release

1. Replace `SHA256SUMS`, `SHA256SUMS.minisig` and `LICENSE` in `native/ghostty` by those of the new version.
2. Check the signature with the public key in Ghostty's `PACKAGING-LIBGHOSTTY.md`: `minisign -Vm SHA256SUMS -P RWQlAjJC23149WL2sEpT/l0QKy7hMIFhYdQOFy0Z7z7PbneUgvlsnYcV`.
3. Set the Zig version that the release names (`minimum_zig_version` in its `build.zig.zon`) in the script and the workflow.
4. Build `browser-wasm`. If `browser.patch` no longer applies, make it again, and search the source for new uses of `@wasmMemoryGrow` and `wasm_allocator`: the workflow fails if the library still contains `memory.grow`.
5. For a new major version compare the headers in `include/ghostty/vt` with `GhosttyNativeLibrary.cs`: option numbers, structures and the type that an option takes (in its comment only) can change under the same function name, and the call then reads or writes other memory. `GhosttyTerminalBehaviourTests` checks what the terminal does with them.

## Continuous integration

`.github/workflows/native-assets.yml` stages every runtime, tests Linux and Windows on both architectures and the browser, and packs. A tag `v<version>` that matches the project's version also publishes to GitHub Packages. Not covered there, so run by hand before a tag: `just test_macos` on a Mac, and the Android and iOS files in an application.

## Packaging

After all desired native runtime assets have been staged, create the package with:

```sh
just pack
```

The project fails the pack operation when no native assets are available or when one half of a required native asset pair is missing. The package uses the standard NuGet runtime layout:

```text
runtimes/win-x64/native/
 ghostty-vt.dll
 conpty.dll
 OpenConsole.exe
runtimes/win-arm64/native/
 ghostty-vt.dll
 conpty.dll
 OpenConsole.exe
runtimes/linux-x64/native/
 libghostty-vt.so
 libmuxer-pty.so
runtimes/linux-arm64/native/
 libghostty-vt.so
 libmuxer-pty.so
runtimes/osx-arm64/native/
 libghostty-vt.dylib
 libmuxer-pty.dylib
runtimes/android-arm64/native/
 libghostty-vt.so
 libmuxer-pty.so
runtimes/android-x64/native/
 libghostty-vt.so
 libmuxer-pty.so
buildTransitive/
 LibGhostty.Net.targets
 browser-wasm/libghostty-vt.a
 ios-arm64/libghostty-vt.a
```

Check the package contents with:

```sh
pwsh scripts/check-package.ps1 artifacts/packages/LibGhostty.Net.1.2.0.nupkg
```

The package includes `README.md` as its NuGet package readme. Build instructions remain repository documentation in this file and are not copied into the package readme.

The published [LibGhostty.Net 1.0.3 package](https://www.nuget.org/packages/LibGhostty.Net/1.0.3) is available on nuget.org.

## Publishing to NuGet

`just publish` builds the package and invokes `dotnet nuget push` with `--interactive`. If `NUGET_API_KEY` is set, the recipe passes it to the push command without embedding the value in the Justfile. Otherwise, the normal NuGet configuration chain and feed credential providers are used:

```powershell
$env:NUGET_SOURCE = "https://your-feed.example/v3/index.json"
just publish
```

For a NuGet API key stored in 1Password, keep only the secret reference in a local, ignored `.env` file:

```dotenv
NUGET_API_KEY=op://<vault>/<item>/<field>
```

Resolve that reference only for the publish process:

```powershell
op run --env-file=.env -- just publish
```

There is no general `nuget login` command that creates a session for package publishing. The standalone `nuget.exe setapikey` command only stores an API key in `NuGet.Config`; it is not a username/password login flow. Avoid storing API keys or passwords directly in the repository.

Publishing to nuget.org requires a nuget.org publishing credential. For CI, prefer [NuGet Trusted Publishing](https://learn.microsoft.com/en-us/nuget/nuget-org/trusted-publishing), which exchanges a GitHub Actions OIDC token for a short-lived credential.

The recipe uses `--skip-duplicate`, so publishing an already-existing package version is treated as a successful no-op.

## Validation expectations

Before publishing a package, run the checks applicable to the native assets being distributed:

```sh
just check
just pack
```

On a Mac, also run `just test_macos`.
