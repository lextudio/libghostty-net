using System.Runtime.InteropServices;
using System.Text;
using G = LibGhostty.GhosttyNativeLibrary;

namespace LibGhostty.Net.Tests;

public sealed unsafe class BrowserRuntimeTests
{
    [Fact]
    public void RuntimeIdentifierIsTheBrowser() =>
        Assert.Equal("browser-wasm", GhosttyRuntimeAssets.RuntimeIdentifier);

    [Fact]
    public void ProcessesCannotBeStarted() =>
        Assert.Throws<PlatformNotSupportedException>(
            () => { _ = GhosttyPtyConnectionFactory.StartAsync(new GhosttyPtyOptions { App = "sh" }); }
        );

    /// <summary>The engine and the program share one memory. A part that both believe to own shows as changed bytes.</summary>
    [Fact]
    public void EngineAndProgramDoNotGetTheSameMemory()
    {
        const int Blocks = 100;
        const int BlockSize = 200_000;
        using var library = new G(TestAssetLocator.RequireGhosttyLibrary());
        Assert.Equal(
            G.Success,
            library.TerminalNew(new G.TerminalOptions { Columns = 80, Rows = 24, MaxScrollback = 16_000_000 }, out var terminal)
        );
        var line = Encoding.UTF8.GetBytes("\u001b[31mline\u001b[0m \u4f60\u597d\r\n");
        var blocks = new IntPtr[Blocks];
        for (var block = 0; block < Blocks; block++)
        {
            blocks[block] = (IntPtr)NativeMemory.Alloc(BlockSize);
            new Span<byte>((void*)blocks[block], BlockSize).Fill((byte)block);
            fixed (byte* pointer = line)
            {
                for (var i = 0; i < 200; i++)
                {
                    library.TerminalWrite(terminal, (IntPtr)pointer, (nuint)line.Length);
                }
            }
        }

        Assert.Equal(G.Success, library.TerminalGetScrollbar(terminal, out var scrollbar));
        Assert.True(scrollbar.Total > 10_000, $"{scrollbar.Total} lines are kept");
        for (var block = 0; block < Blocks; block++)
        {
            Assert.Equal(-1, new ReadOnlySpan<byte>((void*)blocks[block], BlockSize).IndexOfAnyExcept((byte)block));
            NativeMemory.Free((void*)blocks[block]);
        }

        library.TerminalFree(terminal);
    }

    [Fact]
    public void CallbacksOfTwoTerminalsAreKeptApart()
    {
        using var library = new G(TestAssetLocator.RequireGhosttyLibrary());
        var options = new G.TerminalOptions { Columns = 80, Rows = 24 };
        Assert.Equal(G.Success, library.TerminalNew(options, out var first));
        Assert.Equal(G.Success, library.TerminalNew(options, out var second));
        var bells = new List<string>();
        G.TitleChangedCallback onFirst = (_, _) => bells.Add("first");
        G.TitleChangedCallback onSecond = (_, _) => bells.Add("second");
        library.TerminalSet(first, G.TerminalOptionBell, G.GetCallbackPointer(onFirst));
        library.TerminalSet(second, G.TerminalOptionBell, G.GetCallbackPointer(onSecond));

        byte bell = 7;
        library.TerminalWrite(second, (IntPtr)(&bell), 1);
        library.TerminalWrite(first, (IntPtr)(&bell), 1);
        library.TerminalSet(first, G.TerminalOptionBell, IntPtr.Zero);
        library.TerminalWrite(first, (IntPtr)(&bell), 1);

        Assert.Equal(["second", "first"], bells);
        GC.KeepAlive(onFirst);
        GC.KeepAlive(onSecond);
        library.TerminalFree(first);
        library.TerminalFree(second);
    }
}
