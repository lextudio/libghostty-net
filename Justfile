set unstable
set lists
set dotenv-load := true

project := "src/LibGhostty.Net/LibGhostty.Net.csproj"
native_root := justfile_directory() / "artifacts/native"
tests_project := "tests/LibGhostty.Net.Tests/LibGhostty.Net.Tests.csproj"
tests_image := "libghostty-net/ghostty-tests:net10.0"
nuget_package := "artifacts/packages/LibGhostty.Net.1.2.0.nupkg"
nuget_source := env_var_or_default("NUGET_SOURCE", "https://api.nuget.org/v3/index.json")
nuget_push_command := if env_var_or_default("NUGET_API_KEY", "") == "" { "dotnet nuget push \"" + nuget_package + "\" --source \"" + nuget_source + "\" --skip-duplicate --interactive" } else if os() == "windows" { "powershell -NoProfile -NonInteractive -ExecutionPolicy Bypass -File \"" + (justfile_directory() / "scripts/publish-nuget.ps1") + "\" -Package \"" + nuget_package + "\" -Source \"" + nuget_source + "\"" } else { "dotnet nuget push \"" + nuget_package + "\" --source \"" + nuget_source + "\" --api-key \"$NUGET_API_KEY\" --skip-duplicate --interactive" }


[doc('Build the managed library')]
check:
    dotnet build "{{ project }}" --configuration Release --verbosity minimal

[doc('Build native assets for the host and run the managed/native test suite')]
test: native
    dotnet test "{{ tests_project }}" --configuration Release --verbosity minimal

[doc('Build Linux x64 and ARM64 assets and run both Linux test suites in Docker')]
test_linux: (ghostty "linux-x64" "linux-arm64")
    just test_linux_x64
    just test_linux_arm64

[doc('Run the Linux x64 test suite in an amd64 .NET container')]
test_linux_x64:
    docker build --platform linux/amd64 --file "{{ justfile_directory() / "docker/ghostty-tests.Dockerfile" }}" --tag "{{ tests_image }}-linux-x64" "{{ justfile_directory() }}"
    docker run --rm --platform linux/amd64 --workdir /workspace --mount type=bind,source="{{ justfile_directory() }}",target=/workspace --mount type=tmpfs,destination=/workspace/src/LibGhostty.Net/obj --mount type=tmpfs,destination=/workspace/src/LibGhostty.Net/bin --mount type=tmpfs,destination=/workspace/tests/LibGhostty.Net.Tests/obj --mount type=tmpfs,destination=/workspace/tests/LibGhostty.Net.Tests/bin --mount type=volume,source=libghostty-net-tests-nuget-linux-x64,target=/root/.nuget/packages --env LIBGHOSTTY_NATIVE_DIR=/workspace/artifacts/native/linux-x64 "{{ tests_image }}-linux-x64" dotnet test "{{ tests_project }}" --configuration Release --verbosity minimal

[doc('Run the Linux ARM64 test suite in an ARM64 .NET container')]
test_linux_arm64:
    docker build --platform linux/arm64 --file "{{ justfile_directory() / "docker/ghostty-tests.Dockerfile" }}" --tag "{{ tests_image }}-linux-arm64" "{{ justfile_directory() }}"
    docker run --rm --platform linux/arm64 --workdir /workspace --mount type=bind,source="{{ justfile_directory() }}",target=/workspace --mount type=tmpfs,destination=/workspace/src/LibGhostty.Net/obj --mount type=tmpfs,destination=/workspace/src/LibGhostty.Net/bin --mount type=tmpfs,destination=/workspace/tests/LibGhostty.Net.Tests/obj --mount type=tmpfs,destination=/workspace/tests/LibGhostty.Net.Tests/bin --mount type=volume,source=libghostty-net-tests-nuget-linux-arm64,target=/root/.nuget/packages --env LIBGHOSTTY_NATIVE_DIR=/workspace/artifacts/native/linux-arm64 "{{ tests_image }}-linux-arm64" dotnet test "{{ tests_project }}" --configuration Release --verbosity minimal

[doc('Build macOS assets and run the host macOS test suite')]
[macos]
test_macos: (ghostty "osx-arm64")
    dotnet test "{{ tests_project }}" --configuration Release --verbosity minimal

[doc('Build the library for the browser and run the terminal tests in the WebAssembly runtime of .NET')]
test_browser: (ghostty "browser-wasm")
    scripts/test-browser.sh

[doc('Build and package managed code plus all staged native assets')]
pack: check
    dotnet pack "{{ project }}" --configuration Release --no-build --output "artifacts/packages" --verbosity minimal

[doc('Build and publish the NuGet package with configured NuGet credentials')]
publish: pack
    {{ nuget_push_command }}

[doc('Build Ghostty and the embedded Windows Terminal for both supported Windows runtimes')]
[windows]
native_windows: windows_terminal_release_x64 windows_terminal_release_arm64 (ghostty "win-x64" "win-arm64")

[doc('Build the vendored Windows Terminal ConPTY DLL and OpenConsole host for Windows x64')]
[private]
[script("cmd.exe", "/d", "/s", "/c")]
[windows]
windows_terminal_release_x64:
    call "{{ justfile_directory() / "scripts/build-windows-terminal.cmd" }}" x64

[doc('Build the vendored Windows Terminal ConPTY DLL and OpenConsole host for Windows ARM64')]
[private]
[script("cmd.exe", "/d", "/s", "/c")]
[windows]
windows_terminal_release_arm64:
    call "{{ justfile_directory() / "scripts/build-windows-terminal.cmd" }}" arm64

[doc('Build native assets, run tests, and package the NuGet library')]
all: test pack

[doc('Stage libghostty-vt and the Unix PTY helper for the given runtimes, from any host (on Windows with Git Bash)')]
ghostty +rids:
    bash "{{ justfile_directory() / "scripts/build-ghostty.sh" }}" {{ rids }}

[doc('Build the native assets for the current host runtime')]
native:
    {{ if os() == "windows" { "just native_windows" } else if os() == "linux" { "just ghostty linux-x64 linux-arm64" } else if os() == "macos" { "just ghostty osx-arm64" } else { error("Native assets are built on Windows, Linux, and macOS only.") } }}
