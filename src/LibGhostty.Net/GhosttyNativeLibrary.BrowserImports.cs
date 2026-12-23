using System.Runtime.InteropServices;

namespace LibGhostty;

public sealed unsafe partial class GhosttyNativeLibrary
{
    /// <summary>
    /// The functions of the library that the build of a browser program links into its runtime
    /// (buildTransitive/LibGhostty.Net.targets). That build makes its table of calls from these declarations, so every
    /// function that the constructor loads is here too, with the signature of its delegate.
    /// </summary>
    private static class BrowserImports
    {
        private const string Library = "libghostty-vt";

        [DllImport(Library, ExactSpelling = true)]
        public static extern int ghostty_terminal_new(IntPtr allocator, out IntPtr terminal, ushort columns, ushort rows);

        [DllImport(Library, ExactSpelling = true)]
        public static extern void ghostty_terminal_free(IntPtr terminal);

        [DllImport(Library, ExactSpelling = true)]
        public static extern int ghostty_terminal_resize(IntPtr terminal, ushort columns, ushort rows, uint cellWidth, uint cellHeight);

        [DllImport(Library, ExactSpelling = true)]
        public static extern int ghostty_terminal_set(IntPtr terminal, int option, IntPtr value);

        [DllImport(Library, ExactSpelling = true)]
        public static extern void ghostty_terminal_vt_write(IntPtr terminal, IntPtr data, nuint length);

        [DllImport(Library, ExactSpelling = true)]
        public static extern int ghostty_terminal_get(IntPtr terminal, int data, out NativeString title);

        [DllImport(Library, ExactSpelling = true)]
        public static extern int ghostty_terminal_get(IntPtr terminal, int data, out NativeScrollbar scrollbar);

        [DllImport(Library, ExactSpelling = true)]
        public static extern int ghostty_terminal_get(IntPtr terminal, int data, out byte value);

        [DllImport(Library, ExactSpelling = true)]
        public static extern int ghostty_terminal_get(IntPtr terminal, int data, out int value);

        [DllImport(Library, ExactSpelling = true)]
        public static extern int ghostty_key_encoder_new(IntPtr allocator, out IntPtr encoder);

        [DllImport(Library, ExactSpelling = true)]
        public static extern void ghostty_key_encoder_free(IntPtr encoder);

        [DllImport(Library, ExactSpelling = true)]
        public static extern int ghostty_key_encoder_set_from_terminal(IntPtr encoder, IntPtr terminal);

        [DllImport(Library, ExactSpelling = true)]
        public static extern int ghostty_key_encoder_encode(IntPtr encoder, IntPtr eventHandle, IntPtr buffer, nuint bufferSize, out nuint written);

        [DllImport(Library, ExactSpelling = true)]
        public static extern int ghostty_key_event_new(IntPtr allocator, out IntPtr eventHandle);

        [DllImport(Library, ExactSpelling = true)]
        public static extern void ghostty_key_event_free(IntPtr eventHandle);

        [DllImport(Library, ExactSpelling = true)]
        public static extern int ghostty_key_event_set_action(IntPtr eventHandle, int action);

        [DllImport(Library, ExactSpelling = true)]
        public static extern int ghostty_key_event_set_key(IntPtr eventHandle, int key);

        [DllImport(Library, ExactSpelling = true)]
        public static extern int ghostty_key_event_set_mods(IntPtr eventHandle, ushort modifiers);

        [DllImport(Library, ExactSpelling = true)]
        public static extern int ghostty_key_event_set_consumed_mods(IntPtr eventHandle, ushort modifiers);

        [DllImport(Library, EntryPoint = "ghostty_key_event_set_utf8", ExactSpelling = true)]
        private static extern int ByAddress(IntPtr eventHandle, NativeString* utf8);

        [DllImport(Library, ExactSpelling = true)]
        public static extern int ghostty_key_event_set_unshifted_codepoint(IntPtr eventHandle, uint codepoint);

        [DllImport(Library, ExactSpelling = true)]
        public static extern int ghostty_paste_encode(IntPtr data, nuint dataLength, byte bracketed, IntPtr buffer, nuint bufferLength, out nuint written);

        [DllImport(Library, ExactSpelling = true)]
        public static extern int ghostty_mouse_event_new(IntPtr allocator, out IntPtr eventHandle);

        [DllImport(Library, ExactSpelling = true)]
        public static extern void ghostty_mouse_event_free(IntPtr eventHandle);

        [DllImport(Library, ExactSpelling = true)]
        public static extern int ghostty_mouse_event_set_action(IntPtr eventHandle, int action);

        [DllImport(Library, ExactSpelling = true)]
        public static extern int ghostty_mouse_event_set_button(IntPtr eventHandle, int button);

        [DllImport(Library, ExactSpelling = true)]
        public static extern int ghostty_mouse_event_clear_button(IntPtr eventHandle);

        [DllImport(Library, ExactSpelling = true)]
        public static extern int ghostty_mouse_event_set_mods(IntPtr eventHandle, ushort modifiers);

        [DllImport(Library, EntryPoint = "ghostty_mouse_event_set_position", ExactSpelling = true)]
        private static extern int ByAddress(IntPtr eventHandle, NativeMousePosition* position);

        [DllImport(Library, ExactSpelling = true)]
        public static extern int ghostty_mouse_encoder_new(IntPtr allocator, out IntPtr encoder);

        [DllImport(Library, ExactSpelling = true)]
        public static extern void ghostty_mouse_encoder_free(IntPtr encoder);

        [DllImport(Library, ExactSpelling = true)]
        public static extern int ghostty_mouse_encoder_set(IntPtr encoder, int option, IntPtr value);

        [DllImport(Library, ExactSpelling = true)]
        public static extern int ghostty_mouse_encoder_set_from_terminal(IntPtr encoder, IntPtr terminal);

        [DllImport(Library, ExactSpelling = true)]
        public static extern int ghostty_mouse_encoder_encode(IntPtr encoder, IntPtr eventHandle, IntPtr buffer, nuint bufferSize, out nuint written);

        [DllImport(Library, EntryPoint = "ghostty_terminal_scroll_viewport", ExactSpelling = true)]
        private static extern int ByAddress(IntPtr terminal, TerminalScrollViewport* behavior);

        [DllImport(Library, ExactSpelling = true)]
        public static extern void ghostty_render_state_free(IntPtr state);

        [DllImport(Library, ExactSpelling = true)]
        public static extern int ghostty_render_state_new(IntPtr allocator, out IntPtr state);

        [DllImport(Library, ExactSpelling = true)]
        public static extern int ghostty_render_state_update(IntPtr state, IntPtr terminal);

        [DllImport(Library, ExactSpelling = true)]
        public static extern int ghostty_render_state_get(IntPtr state, int data, ref IntPtr handle);

        [DllImport(Library, ExactSpelling = true)]
        public static extern int ghostty_render_state_get(IntPtr state, int data, out NativeColor color);

        [DllImport(Library, ExactSpelling = true)]
        public static extern int ghostty_render_state_get(IntPtr state, int data, IntPtr colors);

        [DllImport(Library, ExactSpelling = true)]
        public static extern int ghostty_render_state_get(IntPtr state, int data, out ushort value);

        [DllImport(Library, ExactSpelling = true)]
        public static extern int ghostty_render_state_get(IntPtr state, int data, out byte value);

        [DllImport(Library, ExactSpelling = true)]
        public static extern int ghostty_render_state_get(IntPtr state, int data, out int value);

        [DllImport(Library, ExactSpelling = true)]
        public static extern int ghostty_render_state_set(IntPtr state, int option, ref int value);

        [DllImport(Library, ExactSpelling = true)]
        public static extern int ghostty_render_state_row_iterator_new(IntPtr allocator, out IntPtr iterator);

        [DllImport(Library, ExactSpelling = true)]
        public static extern void ghostty_render_state_row_iterator_free(IntPtr iterator);

        [DllImport(Library, ExactSpelling = true)]
        public static extern byte ghostty_render_state_row_iterator_next(IntPtr iterator);

        [DllImport(Library, ExactSpelling = true)]
        public static extern int ghostty_render_state_row_get(IntPtr iterator, int data, ref IntPtr cells);

        [DllImport(Library, ExactSpelling = true)]
        public static extern int ghostty_render_state_row_get(IntPtr iterator, int data, out ulong rawRow);

        [DllImport(Library, ExactSpelling = true)]
        public static extern int ghostty_row_get(ulong rawRow, int data, out byte value);

        [DllImport(Library, ExactSpelling = true)]
        public static extern int ghostty_render_state_row_cells_new(IntPtr allocator, out IntPtr cells);

        [DllImport(Library, ExactSpelling = true)]
        public static extern void ghostty_render_state_row_cells_free(IntPtr cells);

        [DllImport(Library, ExactSpelling = true)]
        public static extern int ghostty_render_state_row_cells_select(IntPtr cells, ushort column);

        [DllImport(Library, ExactSpelling = true)]
        public static extern int ghostty_render_state_row_cells_get(IntPtr cells, int data, out ulong rawCell);

        [DllImport(Library, ExactSpelling = true)]
        public static extern int ghostty_render_state_row_cells_get(IntPtr cells, int data, out NativeStyle style);

        [DllImport(Library, ExactSpelling = true)]
        public static extern int ghostty_render_state_row_cells_get(IntPtr cells, int data, out uint value);

        [DllImport(Library, ExactSpelling = true)]
        public static extern int ghostty_render_state_row_cells_get(IntPtr cells, int data, out NativeColor color);

        [DllImport(Library, ExactSpelling = true)]
        public static extern int ghostty_render_state_row_cells_get(IntPtr cells, int data, ref NativeCodepointBuffer buffer);

        [DllImport(Library, ExactSpelling = true)]
        public static extern int ghostty_cell_get(ulong cell, int data, out int wide);

        [DllImport(Library, ExactSpelling = true)]
        public static extern IntPtr ghostty_version();

        // WebAssembly passes a C structure by its address.

        public static int ghostty_key_event_set_utf8(IntPtr eventHandle, NativeString utf8) => ByAddress(eventHandle, &utf8);

        public static int ghostty_mouse_event_set_position(IntPtr eventHandle, NativeMousePosition position) => ByAddress(eventHandle, &position);

        public static int ghostty_terminal_scroll_viewport(IntPtr terminal, TerminalScrollViewport behavior) => ByAddress(terminal, &behavior);
    }
}
