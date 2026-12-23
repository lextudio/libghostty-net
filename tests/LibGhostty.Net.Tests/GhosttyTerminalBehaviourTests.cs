using System.Runtime.InteropServices;
using System.Text;
using G = LibGhostty.GhosttyNativeLibrary;

namespace LibGhostty.Net.Tests;

/// <summary>
/// Option numbers and structure layouts are copied from the C headers by hand, and a wrong one makes no call fail: it
/// selects another option or reads other bytes. These tests check what the terminal does with them.
/// </summary>
public sealed unsafe class GhosttyTerminalBehaviourTests : IDisposable
{
    private readonly G _library = new(TestAssetLocator.RequireGhosttyLibrary());
    private readonly IntPtr _terminal;

    public GhosttyTerminalBehaviourTests() => _terminal = NewTerminal(maxScrollback: 1_000_000);

    public void Dispose()
    {
        _library.TerminalFree(_terminal);
        _library.Dispose();
    }

    [Fact]
    public void LoadedLibraryReportsItsVersion() =>
        Assert.StartsWith("1.", _library.Version, StringComparison.Ordinal);

    [Fact]
    public void CellReportsStyleAndColors()
    {
        Write("\u001b[1;3;4;9;38;2;10;20;30;48;5;4mX\u001b[0;2;5;7;8;21;53mY");

        var (first, foreground) = ReadCell(0);
        Assert.Equal(
            [1, 1, 0, 0, 0, 0, 1, 0, 1],
            Attributes(first)
        );
        Assert.Equal(G.StyleColorTagRgb, first.Foreground.Tag);
        Assert.Equal((10, 20, 30), Rgb(first.Foreground.Value.Rgb));
        Assert.Equal(G.StyleColorTagPalette, first.Background.Tag);
        Assert.Equal(4, first.Background.Value.Palette);
        Assert.Equal((10, 20, 30), Rgb(foreground));

        var (second, _) = ReadCell(1);
        Assert.Equal(
            [0, 0, 1, 1, 1, 1, 0, 1, 2],
            Attributes(second)
        );
    }

    [Fact]
    public void CellReportsItsCodePoints()
    {
        Write("e\u0301\u4e2d");

        WithCell(0, cells =>
        {
            Span<uint> codepoints = stackalloc uint[4];
            codepoints.Fill(0xffff);
            Assert.Equal(G.Success, _library.RowCellsGetU32(cells, G.RenderStateRowCellsDataGraphemesLength, out var count));
            Assert.Equal(2u, count);
            Assert.Equal(G.Success, _library.RowCellsGetGraphemes(cells, codepoints, out var length));
            Assert.Equal(2, length);
            Assert.Equal([(uint)'e', 0x301u, 0xffffu, 0xffffu], codepoints.ToArray());

            codepoints.Fill(0xffff);
            Assert.Equal(G.OutOfSpace, _library.RowCellsGetGraphemes(cells, codepoints[..1], out length));
            Assert.Equal(2, length);
            Assert.Equal([(uint)'e', 0xffffu, 0xffffu, 0xffffu], codepoints.ToArray());
        });
        WithCell(1, cells =>
        {
            Span<uint> codepoints = stackalloc uint[4];
            Assert.Equal(G.Success, _library.RowCellsGetGraphemes(cells, codepoints, out var length));
            Assert.Equal((1, 0x4e2du), (length, codepoints[0]));
            Assert.Equal(G.Success, _library.RowCellsGetRaw(cells, out var raw));
            Assert.Equal(G.Success, _library.CellGetWide(raw, out var wide));
            Assert.Equal(1, wide);
        });
        WithCell(5, cells =>
        {
            Assert.Equal(G.Success, _library.RowCellsGetGraphemes(cells, stackalloc uint[4], out var length));
            Assert.Equal(0, length);
        });
    }

    [Fact]
    public void DefaultColorsAndPaletteAreUsed()
    {
        var palette = new byte[256 * 3];
        palette[3] = 7;
        palette[4] = 8;
        palette[5] = 9;
        fixed (byte* p = palette)
        {
            Assert.Equal(G.Success, _library.TerminalSet(_terminal, G.TerminalOptionColorPalette, (IntPtr)p));
        }

        var foreground = new G.NativeColor { Red = 1, Green = 2, Blue = 3 };
        var background = new G.NativeColor { Red = 4, Green = 5, Blue = 6 };
        Assert.Equal(G.Success, _library.TerminalSet(_terminal, G.TerminalOptionColorForeground, (IntPtr)(&foreground)));
        Assert.Equal(G.Success, _library.TerminalSet(_terminal, G.TerminalOptionColorBackground, (IntPtr)(&background)));
        Write("\u001b[31mR");

        Assert.Equal((7, 8, 9), Rgb(ReadCell(0).Foreground));
        WithRenderState(state =>
        {
            Assert.Equal(G.Success, _library.RenderStateGetColor(state, G.RenderStateDataColorForeground, out var fg));
            Assert.Equal(G.Success, _library.RenderStateGetColor(state, G.RenderStateDataColorBackground, out var bg));
            Assert.Equal((1, 2, 3), Rgb(fg));
            Assert.Equal((4, 5, 6), Rgb(bg));
            var colors = new G.NativeColor[G.RenderStatePaletteLength];
            Assert.Equal(G.Success, _library.RenderStateColorsGet(state, colors));
            Assert.Equal((7, 8, 9), Rgb(colors[1]));
        });
    }

    [Fact]
    public void CallbacksReportRepliesBellAndTitle()
    {
        var reply = new StringBuilder();
        var bells = 0;
        var titles = 0;
        G.WritePtyCallback onWrite = (_, _, data, length) =>
            reply.Append(Encoding.UTF8.GetString(new ReadOnlySpan<byte>((void*)data, (int)length)));
        G.TitleChangedCallback onBell = (_, _) => bells++;
        G.TitleChangedCallback onTitle = (_, _) => titles++;
        _library.TerminalSet(_terminal, G.TerminalOptionWritePty, G.GetCallbackPointer(onWrite));
        _library.TerminalSet(_terminal, G.TerminalOptionBell, G.GetCallbackPointer(onBell));
        _library.TerminalSet(_terminal, G.TerminalOptionTitleChanged, G.GetCallbackPointer(onTitle));

        Write("\u0007\u001b]2;a title\u0007\u001b[6n");

        Assert.Equal((1, 1, "\u001b[1;1R"), (bells, titles, reply.ToString()));
        Assert.Equal(G.Success, _library.TerminalGetTitle(_terminal, out var title));
        Assert.Equal("a title", Marshal.PtrToStringUTF8(title.Pointer, (int)title.Length));
        GC.KeepAlive(onWrite);
        GC.KeepAlive(onBell);
        GC.KeepAlive(onTitle);
    }

    [Fact]
    public void ViewportScrollsThroughTheScrollback()
    {
        Write(string.Concat(Enumerable.Range(0, 100).Select(i => $"line {i}\r\n")));

        var bottom = Scrollbar(_terminal);
        Assert.Equal(101u, bottom.Total);
        Assert.Equal(bottom.Total - bottom.Length, bottom.Offset);
        Scroll(G.ScrollViewportTop, 0);
        Assert.Equal(0u, Scrollbar(_terminal).Offset);
        Scroll(G.ScrollViewportDelta, 5);
        Assert.Equal(5u, Scrollbar(_terminal).Offset);
        Scroll(G.ScrollViewportBottom, 0);
        Assert.Equal(bottom.Offset, Scrollbar(_terminal).Offset);
    }

    [Fact]
    public void NoScrollbackIsKeptWhenNoneIsAskedFor()
    {
        var terminal = NewTerminal(maxScrollback: 0);
        try
        {
            Write(string.Concat(Enumerable.Range(0, 100).Select(i => $"line {i}\r\n")), terminal);
            var scrollbar = Scrollbar(terminal);
            Assert.Equal(scrollbar.Length, scrollbar.Total);
        }
        finally
        {
            _library.TerminalFree(terminal);
        }
    }

    [Fact]
    public void KeysFollowTheModesOfTheTerminal()
    {
        Assert.Equal("\u001b[A", EncodeKey(G.KeyArrowUp));
        Write("\u001b[?1h");
        Assert.Equal("\u001bOA", EncodeKey(G.KeyArrowUp));
        Assert.Equal("a", EncodeKey(G.KeyA, "a"));
        Assert.Equal("\u0003", EncodeKey(G.KeyA + 2, "", 'c', modifiers: 2));
    }

    [Fact]
    public void MouseIsReportedInCells()
    {
        Assert.Equal("", EncodeMouse(G.MouseEventActionPress, G.MouseButtonLeft, 25, 35, pressed: true));
        Write("\u001b[?1003h\u001b[?1006h");
        Assert.Equal("\u001b[<0;3;2M", EncodeMouse(G.MouseEventActionPress, G.MouseButtonLeft, 25, 35, pressed: true));
        Assert.Equal("\u001b[<32;4;2M", EncodeMouse(G.MouseEventActionMotion, G.MouseButtonLeft, 35, 35, pressed: true));
        Assert.Equal("\u001b[<0;3;2m", EncodeMouse(G.MouseEventActionRelease, G.MouseButtonLeft, 25, 35, pressed: false));
    }

    private static int[] Attributes(G.NativeStyle style) =>
        [style.Bold, style.Italic, style.Faint, style.Blink, style.Inverse, style.Invisible, style.Strikethrough, style.Overline, style.Underline];

    private static (int, int, int) Rgb(G.NativeColor color) => (color.Red, color.Green, color.Blue);

    private IntPtr NewTerminal(nuint maxScrollback)
    {
        Assert.Equal(
            G.Success,
            _library.TerminalNew(new G.TerminalOptions { Columns = 80, Rows = 24, MaxScrollback = maxScrollback }, out var terminal)
        );
        return terminal;
    }

    private void Write(string text, IntPtr terminal = 0)
    {
        var bytes = Encoding.UTF8.GetBytes(text);
        fixed (byte* p = bytes)
        {
            _library.TerminalWrite(terminal == 0 ? _terminal : terminal, (IntPtr)p, (nuint)bytes.Length);
        }
    }

    private G.NativeScrollbar Scrollbar(IntPtr terminal)
    {
        Assert.Equal(G.Success, _library.TerminalGetScrollbar(terminal, out var scrollbar));
        return scrollbar;
    }

    private void Scroll(int tag, int delta) =>
        _library.ScrollViewport(
            _terminal,
            new G.TerminalScrollViewport { Tag = tag, Value = new G.TerminalScrollViewportValue { Delta = delta } }
        );

    private void WithRenderState(Action<IntPtr> action)
    {
        Assert.Equal(G.Success, _library.RenderStateNew(out var state));
        try
        {
            Assert.Equal(G.Success, _library.RenderStateUpdate(state, _terminal));
            action(state);
        }
        finally
        {
            _library.RenderStateFree(state);
        }
    }

    private void WithCell(ushort column, Action<IntPtr> action) =>
        WithRenderState(state =>
        {
            Assert.Equal(G.Success, _library.RowIteratorNew(out var rows));
            Assert.Equal(G.Success, _library.RowCellsNew(out var cells));
            try
            {
                Assert.Equal(G.Success, _library.RenderStateGetHandle(state, G.RenderStateDataRowIterator, ref rows));
                Assert.True(_library.RowIteratorNext(rows));
                Assert.Equal(G.Success, _library.RowGetCells(rows, ref cells));
                Assert.Equal(G.Success, _library.RowCellsSelect(cells, column));
                action(cells);
            }
            finally
            {
                _library.RowCellsFree(cells);
                _library.RowIteratorFree(rows);
            }
        });

    private (G.NativeStyle Style, G.NativeColor Foreground) ReadCell(ushort column)
    {
        (G.NativeStyle, G.NativeColor) cell = default;
        WithCell(column, cells =>
        {
            Assert.Equal(G.Success, _library.RowCellsGetStyle(cells, out var style));
            _library.RowCellsGetColor(cells, G.RenderStateRowCellsDataForegroundColor, out var foreground);
            cell = (style, foreground);
        });
        return cell;
    }

    private string EncodeKey(int key, string text = "", char codepoint = '\0', ushort modifiers = 0)
    {
        Assert.Equal(G.Success, _library.KeyEncoderNew(out var encoder));
        Assert.Equal(G.Success, _library.KeyEventNew(out var keyEvent));
        try
        {
            _library.KeyEncoderSetFromTerminal(encoder, _terminal);
            _library.KeyEventSetAction(keyEvent, G.KeyActionPress);
            _library.KeyEventSetKey(keyEvent, key);
            _library.KeyEventSetMods(keyEvent, modifiers);
            _library.KeyEventSetUnshiftedCodepoint(keyEvent, codepoint);
            var utf8 = Encoding.UTF8.GetBytes(text);
            var buffer = stackalloc byte[64];
            fixed (byte* p = utf8)
            {
                _library.KeyEventSetUtf8(keyEvent, (IntPtr)p, (nuint)utf8.Length);
                Assert.Equal(G.Success, _library.KeyEncoderEncode(encoder, keyEvent, (IntPtr)buffer, 64, out var written));
                return Encoding.UTF8.GetString(buffer, (int)written);
            }
        }
        finally
        {
            _library.KeyEventFree(keyEvent);
            _library.KeyEncoderFree(encoder);
        }
    }

    private string EncodeMouse(int action, int button, float x, float y, bool pressed)
    {
        Assert.Equal(G.Success, _library.MouseEncoderNew(out var encoder));
        Assert.Equal(G.Success, _library.MouseEventNew(out var mouseEvent));
        try
        {
            _library.MouseEncoderSetFromTerminal(encoder, _terminal);
            var size = new G.NativeMouseEncoderSize
            {
                Size = (nuint)sizeof(G.NativeMouseEncoderSize),
                ScreenWidth = 800,
                ScreenHeight = 480,
                CellWidth = 10,
                CellHeight = 20,
            };
            _library.MouseEncoderSetOption(encoder, G.MouseEncoderOptionSize, ref size);
            _library.MouseEncoderSetByteOption(encoder, G.MouseEncoderOptionAnyButtonPressed, pressed ? (byte)1 : (byte)0);
            _library.MouseEventSetAction(mouseEvent, action);
            _library.MouseEventSetButton(mouseEvent, button);
            _library.MouseEventSetPosition(mouseEvent, new G.NativeMousePosition { X = x, Y = y });
            var buffer = stackalloc byte[64];
            Assert.Equal(G.Success, _library.MouseEncoderEncode(encoder, mouseEvent, (IntPtr)buffer, 64, out var written));
            return Encoding.UTF8.GetString(buffer, (int)written);
        }
        finally
        {
            _library.MouseEventFree(mouseEvent);
            _library.MouseEncoderFree(encoder);
        }
    }
}
