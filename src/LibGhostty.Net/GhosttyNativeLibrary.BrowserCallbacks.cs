using System.Runtime.CompilerServices;
using System.Runtime.InteropServices;

namespace LibGhostty;

public sealed unsafe partial class GhosttyNativeLibrary
{
    /// <summary>
    /// What the terminal calls back in a browser. The runtime there cannot make a function from a delegate: a delegate gets
    /// a unique number instead, which becomes one of the fixed functions here when the option is set.
    /// </summary>
    private static class BrowserCallbacks
    {
        private static readonly Dictionary<IntPtr, WeakReference<Delegate>> s_added = [];
        private static readonly Dictionary<(IntPtr Terminal, int Option), Delegate> s_bound = [];

        public static IntPtr Add(Delegate callback)
        {
            foreach (var (number, added) in s_added)
            {
                if (!added.TryGetTarget(out _))
                {
                    s_added.Remove(number);
                    NativeMemory.Free((void*)number);
                }
            }

            // The address of a byte: no other value that an option can have is equal to it.
            var pointer = (IntPtr)NativeMemory.Alloc(1);
            s_added.Add(pointer, new WeakReference<Delegate>(callback));
            return pointer;
        }

        /// <summary>The value for the native option: a function for a number of <see cref="Add"/>, otherwise the value itself.</summary>
        public static IntPtr Bind(IntPtr terminal, int option, IntPtr value)
        {
            IntPtr function = option switch
            {
                TerminalOptionWritePty => (IntPtr)(delegate* unmanaged[Cdecl]<IntPtr, IntPtr, IntPtr, nuint, void>)&WritePty,
                TerminalOptionBell => (IntPtr)(delegate* unmanaged[Cdecl]<IntPtr, IntPtr, void>)&Bell,
                TerminalOptionTitleChanged => (IntPtr)(delegate* unmanaged[Cdecl]<IntPtr, IntPtr, void>)&TitleChanged,
                TerminalOptionSize => (IntPtr)(delegate* unmanaged[Cdecl]<IntPtr, IntPtr, IntPtr, byte>)&Size,
                TerminalOptionDeviceAttributes => (IntPtr)(delegate* unmanaged[Cdecl]<IntPtr, IntPtr, IntPtr, byte>)&DeviceAttributes,
                _ => IntPtr.Zero,
            };
            if (function == IntPtr.Zero)
            {
                return value;
            }

            if (s_added.TryGetValue(value, out var added) && added.TryGetTarget(out var callback))
            {
                s_bound[(terminal, option)] = callback;
                return function;
            }

            s_bound.Remove((terminal, option));
            return value;
        }

        public static void Remove(IntPtr terminal)
        {
            foreach (var key in s_bound.Keys)
            {
                if (key.Terminal == terminal)
                {
                    s_bound.Remove(key);
                }
            }
        }

        private static T? Find<T>(IntPtr terminal, int option)
            where T : Delegate => s_bound.TryGetValue((terminal, option), out var callback) ? (T)callback : null;

        [UnmanagedCallersOnly(CallConvs = [typeof(CallConvCdecl)], EntryPoint = "libghostty_net_write_pty")]
        private static void WritePty(IntPtr terminal, IntPtr userdata, IntPtr data, nuint length) =>
            Find<WritePtyCallback>(terminal, TerminalOptionWritePty)?.Invoke(terminal, userdata, data, length);

        [UnmanagedCallersOnly(CallConvs = [typeof(CallConvCdecl)], EntryPoint = "libghostty_net_bell")]
        private static void Bell(IntPtr terminal, IntPtr userdata) =>
            Find<TitleChangedCallback>(terminal, TerminalOptionBell)?.Invoke(terminal, userdata);

        [UnmanagedCallersOnly(CallConvs = [typeof(CallConvCdecl)], EntryPoint = "libghostty_net_title_changed")]
        private static void TitleChanged(IntPtr terminal, IntPtr userdata) =>
            Find<TitleChangedCallback>(terminal, TerminalOptionTitleChanged)?.Invoke(terminal, userdata);

        [UnmanagedCallersOnly(CallConvs = [typeof(CallConvCdecl)], EntryPoint = "libghostty_net_size")]
        private static byte Size(IntPtr terminal, IntPtr userdata, IntPtr output) =>
            Find<SizeCallback>(terminal, TerminalOptionSize)?.Invoke(terminal, userdata, output) ?? 0;

        [UnmanagedCallersOnly(CallConvs = [typeof(CallConvCdecl)], EntryPoint = "libghostty_net_device_attributes")]
        private static byte DeviceAttributes(IntPtr terminal, IntPtr userdata, IntPtr output) =>
            Find<DeviceAttributesCallback>(terminal, TerminalOptionDeviceAttributes)?.Invoke(terminal, userdata, output) ?? 0;
    }
}
