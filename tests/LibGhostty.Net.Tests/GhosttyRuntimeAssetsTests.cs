using System.Runtime.CompilerServices;
using System.Text.RegularExpressions;
using System.Xml.Linq;
using LibGhostty;

namespace LibGhostty.Net.Tests;

public sealed class GhosttyRuntimeAssetsTests
{
	[Theory]
	[InlineData(true, false, false, false, System.Runtime.InteropServices.Architecture.X64, "win-x64")]
	[InlineData(true, false, false, false, System.Runtime.InteropServices.Architecture.Arm64, "win-arm64")]
	[InlineData(false, true, false, false, System.Runtime.InteropServices.Architecture.Arm64, "linux-arm64")]
	[InlineData(false, false, true, false, System.Runtime.InteropServices.Architecture.Arm64, "osx-arm64")]
	[InlineData(false, false, false, true, System.Runtime.InteropServices.Architecture.Arm64, "android-arm64")]
	[InlineData(false, false, false, true, System.Runtime.InteropServices.Architecture.X64, "android-x64")]
	public void RuntimeIdentifierUsesTheOperatingSystemAndProcessArchitecture(
		bool isWindows,
		bool isLinux,
		bool isMacOS,
		bool isAndroid,
		System.Runtime.InteropServices.Architecture architecture,
		string expected
	)
	{
		Assert.Equal(expected, GhosttyRuntimeAssets.ResolveRuntimeIdentifier(isWindows, isLinux, isMacOS, isAndroid, architecture));
	}

    /// <summary>The linker of an iOS application drops every function that the targets of the package do not name.</summary>
    [Fact]
    public void TheTargetsNameEveryFunctionThatTheLibraryLoads()
    {
        var source = Path.Combine(TestFolder(), "..", "..", "src", "LibGhostty.Net");
        var loaded = Regex.Matches(File.ReadAllText(Path.Combine(source, "GhosttyNativeLibrary.cs")), "\\bLoad<\\w+>\\(\\s*\"(\\w+)\"")
            .Select(match => match.Groups[1].Value).Distinct().Order();
        var named = XDocument.Load(Path.Combine(source, "buildTransitive", "LibGhostty.Net.targets"))
            .Descendants("LibGhosttyFunction").Single().Attribute("Include")!.Value
            .Split(';', StringSplitOptions.TrimEntries).Order();

        Assert.Equal(loaded, named);
    }

    private static string TestFolder([CallerFilePath] string file = "") => Path.GetDirectoryName(file)!;

    [Fact]
    public void ExplicitGhosttyPathIsNormalizedAndReturned()
    {
        var directory = Directory.CreateTempSubdirectory("libghostty-assets-");
        try
        {
            var file = Path.Combine(directory.FullName, "ghostty-vt.test");
            File.WriteAllBytes(file, [1, 2, 3]);

            var resolved = GhosttyRuntimeAssets.ResolveGhosttyLibrary(file);

            Assert.Equal(Path.GetFullPath(file), resolved);
        }
        finally
        {
            directory.Delete(recursive: true);
        }
    }

    [Fact]
    public void MissingExplicitGhosttyPathFailsFast()
    {
        var missing = Path.Combine(Path.GetTempPath(), Guid.NewGuid().ToString("N"), "ghostty-vt.dll");

        Assert.Throws<FileNotFoundException>(() => GhosttyRuntimeAssets.ResolveGhosttyLibrary(missing));
    }

    [Fact]
    public void ExplicitPtyPathIsNormalizedAndReturnedOnUnix()
    {
        if (OperatingSystem.IsWindows())
        {
            Assert.Throws<PlatformNotSupportedException>(() => GhosttyRuntimeAssets.ResolvePtyHelper());
            return;
        }

        var directory = Directory.CreateTempSubdirectory("libghostty-pty-");
        try
        {
            var file = Path.Combine(directory.FullName, GhosttyRuntimeAssets.PtyHelperFileName);
            File.WriteAllBytes(file, [1, 2, 3]);

            var resolved = GhosttyRuntimeAssets.ResolvePtyHelper(file);

            Assert.Equal(Path.GetFullPath(file), resolved);
        }
        finally
        {
            directory.Delete(recursive: true);
        }
    }

    [Fact]
    public void WindowsAssetsAreRejectedOnNonWindows()
    {
        if (!OperatingSystem.IsWindows())
        {
            Assert.Throws<PlatformNotSupportedException>(
                () => GhosttyRuntimeAssets.ResolveWindowsTerminalAssets()
            );
        }
    }
}
