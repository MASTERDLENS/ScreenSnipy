using System;
using System.Drawing;

namespace MiniSnip
{
    internal sealed class WindowInfo
    {
        internal WindowInfo(IntPtr handle, Rectangle bounds)
        {
            Handle = handle;
            Bounds = bounds;
        }

        internal IntPtr Handle { get; private set; }

        internal Rectangle Bounds { get; private set; }
    }

    internal static class WindowTargetResolver
    {
        internal static WindowInfo Find(Point screenPoint, WindowInfo[] windows)
        {
            for (int index = 0; index < windows.Length; index++)
            {
                if (windows[index].Bounds.Contains(screenPoint))
                {
                    return windows[index];
                }
            }

            return null;
        }
    }

    internal static class SelectionGeometry
    {
        internal static Rectangle Normalize(Point first, Point second)
        {
            return Rectangle.FromLTRB(
                Math.Min(first.X, second.X),
                Math.Min(first.Y, second.Y),
                Math.Max(first.X, second.X),
                Math.Max(first.Y, second.Y));
        }

        internal static Point ConstrainToSquare(Point start, Point current, Rectangle clientBounds)
        {
            int directionX = current.X < start.X ? -1 : 1;
            int directionY = current.Y < start.Y ? -1 : 1;
            int requestedSide = Math.Max(Math.Abs(current.X - start.X), Math.Abs(current.Y - start.Y));
            int horizontalLimit = directionX < 0 ? start.X - clientBounds.Left : clientBounds.Right - start.X;
            int verticalLimit = directionY < 0 ? start.Y - clientBounds.Top : clientBounds.Bottom - start.Y;
            int side = Math.Max(0, Math.Min(requestedSide, Math.Min(horizontalLimit, verticalLimit)));

            return new Point(start.X + (directionX * side), start.Y + (directionY * side));
        }
    }
}
