using System;
using System.Drawing;
using System.Runtime.InteropServices;

namespace MiniSnip
{
    internal static class NativeMethods
    {
        internal const int WmHotkey = 0x0312;
        internal const uint ModAlt = 0x0001;
        internal const uint VkW = 0x57;
        internal const int GwlExStyle = -20;
        internal const int WsExToolWindow = 0x00000080;
        internal const int DwmwaExtendedFrameBounds = 9;
        internal const int DwmwaCloaked = 14;
        internal const uint WdaExcludeFromCapture = 0x11;
        private static readonly int NativeRectangleSize = Marshal.SizeOf(typeof(NativeRectangle));

        internal delegate bool EnumWindowsProc(IntPtr windowHandle, IntPtr parameter);

        [StructLayout(LayoutKind.Sequential)]
        internal struct NativeRectangle
        {
            internal int Left;
            internal int Top;
            internal int Right;
            internal int Bottom;

            internal Rectangle ToRectangle()
            {
                return Rectangle.FromLTRB(Left, Top, Right, Bottom);
            }
        }

        [DllImport("user32.dll", SetLastError = true)]
        [return: MarshalAs(UnmanagedType.Bool)]
        internal static extern bool RegisterHotKey(IntPtr windowHandle, int id, uint modifiers, uint virtualKey);

        [DllImport("user32.dll", SetLastError = true)]
        [return: MarshalAs(UnmanagedType.Bool)]
        internal static extern bool UnregisterHotKey(IntPtr windowHandle, int id);

        [DllImport("user32.dll")]
        [return: MarshalAs(UnmanagedType.Bool)]
        internal static extern bool EnumWindows(EnumWindowsProc callback, IntPtr parameter);

        [DllImport("user32.dll")]
        [return: MarshalAs(UnmanagedType.Bool)]
        internal static extern bool IsWindowVisible(IntPtr windowHandle);

        [DllImport("user32.dll")]
        [return: MarshalAs(UnmanagedType.Bool)]
        internal static extern bool IsIconic(IntPtr windowHandle);

        [DllImport("user32.dll", SetLastError = true)]
        [return: MarshalAs(UnmanagedType.Bool)]
        internal static extern bool GetWindowRect(IntPtr windowHandle, out NativeRectangle rectangle);

        [DllImport("user32.dll", SetLastError = true)]
        internal static extern int GetWindowTextLength(IntPtr windowHandle);

        [DllImport("user32.dll", SetLastError = true)]
        internal static extern int GetWindowLong(IntPtr windowHandle, int index);

        [DllImport("user32.dll")]
        internal static extern IntPtr GetShellWindow();

        [DllImport("user32.dll")]
        internal static extern uint GetWindowThreadProcessId(IntPtr windowHandle, out uint processId);

        [DllImport("kernel32.dll")]
        internal static extern uint GetCurrentProcessId();

        [DllImport("user32.dll")]
        [return: MarshalAs(UnmanagedType.Bool)]
        private static extern bool SetProcessDPIAware();

        [DllImport("user32.dll", EntryPoint = "SetProcessDpiAwarenessContext")]
        [return: MarshalAs(UnmanagedType.Bool)]
        private static extern bool SetProcessDpiAwarenessContext(IntPtr dpiContext);

        [DllImport("user32.dll")]
        [return: MarshalAs(UnmanagedType.Bool)]
        internal static extern bool SetWindowDisplayAffinity(IntPtr windowHandle, uint affinity);

        [DllImport("dwmapi.dll")]
        internal static extern int DwmFlush();

        [DllImport("dwmapi.dll")]
        private static extern int DwmGetWindowAttribute(
            IntPtr windowHandle,
            int attribute,
            out NativeRectangle value,
            int valueSize);

        [DllImport("dwmapi.dll")]
        private static extern int DwmGetWindowAttribute(
            IntPtr windowHandle,
            int attribute,
            out int value,
            int valueSize);

        internal static void EnableBestEffortDpiAwareness()
        {
            try
            {
                // Per-monitor V2 awareness keeps Win32 rectangles aligned with screenshot pixels.
                if (SetProcessDpiAwarenessContext(new IntPtr(-4)))
                {
                    return;
                }
            }
            catch (EntryPointNotFoundException)
            {
            }

            try
            {
                SetProcessDPIAware();
            }
            catch (EntryPointNotFoundException)
            {
            }
        }

        internal static bool TryGetExtendedFrameBounds(IntPtr windowHandle, out Rectangle bounds)
        {
            NativeRectangle nativeBounds;
            try
            {
                if (DwmGetWindowAttribute(
                    windowHandle,
                    DwmwaExtendedFrameBounds,
                    out nativeBounds,
                    NativeRectangleSize) == 0)
                {
                    bounds = nativeBounds.ToRectangle();
                    return true;
                }
            }
            catch (DllNotFoundException)
            {
            }

            if (GetWindowRect(windowHandle, out nativeBounds))
            {
                bounds = nativeBounds.ToRectangle();
                return true;
            }

            bounds = Rectangle.Empty;
            return false;
        }

        internal static bool IsCloaked(IntPtr windowHandle)
        {
            int cloaked;
            try
            {
                return DwmGetWindowAttribute(
                    windowHandle,
                    DwmwaCloaked,
                    out cloaked,
                    sizeof(int)) == 0 && cloaked != 0;
            }
            catch (DllNotFoundException)
            {
                return false;
            }
        }
    }
}
