# Fails if the package lacks a native file of a supported platform or a third-party notice: check-package.ps1 <nupkg>
param([Parameter(Mandatory)][string]$Package)
$ErrorActionPreference = 'Stop'

$required = @{
  'win-x64' = 'ghostty-vt.dll', 'conpty.dll', 'OpenConsole.exe'
  'win-arm64' = 'ghostty-vt.dll', 'conpty.dll', 'OpenConsole.exe'
  'linux-x64' = 'libghostty-vt.so', 'libmuxer-pty.so'
  'linux-arm64' = 'libghostty-vt.so', 'libmuxer-pty.so'
  'osx-arm64' = 'libghostty-vt.dylib', 'libmuxer-pty.dylib'
  'android-arm64' = 'libghostty-vt.so', 'libmuxer-pty.so'
  'android-x64' = 'libghostty-vt.so', 'libmuxer-pty.so'
}
$expected = @(foreach ($rid in $required.Keys) { foreach ($file in $required[$rid]) { "runtimes/$rid/native/$file" } }) +
  'buildTransitive/LibGhostty.Net.targets', 'buildTransitive/browser-wasm/libghostty-vt.a', 'buildTransitive/ios-arm64/libghostty-vt.a',
  'THIRD-PARTY-NOTICES/Ghostty/LICENSE', 'THIRD-PARTY-NOTICES/WindowsTerminal/LICENSE', 'THIRD-PARTY-NOTICES/WindowsTerminal/NOTICE.md'

Add-Type -AssemblyName System.IO.Compression.FileSystem
$archive = [System.IO.Compression.ZipFile]::OpenRead((Resolve-Path -LiteralPath $Package).Path)
try { $entries = @($archive.Entries.FullName) } finally { $archive.Dispose() }
$missing = @($expected | Where-Object { $entries -notcontains $_ })
if ($missing) { throw "The package lacks: $($missing -join ', ')" }
Write-Host "$Package has all $($expected.Count) expected files."
