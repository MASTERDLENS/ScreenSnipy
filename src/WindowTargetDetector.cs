using System;
using System.Collections.Generic;
using System.Drawing;

namespace MiniSnip
{
    internal static class WindowTargetDetector
    {
        internal static WindowInfo[] Detect(Rectangle screenBounds)
        {
            List<WindowInfo> windows = new List<WindowInfo>(16);
            IntPtr shellWindow = NativeMethods.GetShellWindow();
            uint currentProcessId = NativeMethods.GetCurrentProcessId();
            NativeMethods.EnumWindows(delegate(IntPtr windowHandle, IntPtr parameter)
            {
                uint processId;
                Rectangle bounds;

                if (windowHandle == shellWindow
                    || !NativeMethods.IsWindowVisible(windowHandle)
                    || NativeMethods.IsIconic(windowHandle)
                    || NativeMethods.IsCloaked(windowHandle)
                    || NativeMethods.GetWindowTextLength(windowHandle) == 0
                    || (NativeMethods.GetWindowLong(windowHandle, NativeMethods.GwlExStyle)
                        & NativeMethods.WsExToolWindow) != 0)
                {
                    return true;
                }

                NativeMethods.GetWindowThreadProcessId(windowHandle, out processId);
                if (processId == currentProcessId
                    || !NativeMethods.TryGetExtendedFrameBounds(windowHandle, out bounds))
                {
                    return true;
                }

                bounds = Rectangle.Intersect(bounds, screenBounds);
                if (bounds.Width < 80 || bounds.Height < 50)
                {
                    return true;
                }

                windows.Add(new WindowInfo(windowHandle, bounds));
                return true;
            }, IntPtr.Zero);

            return windows.ToArray();
        }
    }
}
