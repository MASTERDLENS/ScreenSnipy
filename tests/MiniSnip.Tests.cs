using System;
using System.Collections.Generic;
using System.Drawing;

namespace MiniSnip.Tests
{
    internal static class TestProgram
    {
        private static int _failures;

        [STAThread]
        private static void Main()
        {
            Run("Normalize rectangle", TestNormalize);
            Run("Square selection", TestSquareSelection);
            Run("Square selection stays in bounds", TestSquareSelectionBounds);
            Run("Topmost window wins", TestTopmostWindowPriority);
            Run("No window outside visible targets", TestNoWindowOutsideTargets);
            Run("Overlay constructs on current desktop", TestOverlayConstruction);

            if (_failures != 0)
            {
                Console.Error.WriteLine(_failures + " test(s) failed.");
                Environment.Exit(1);
            }

            Console.WriteLine("All MiniSnip tests passed.");
        }

        private static void Run(string name, Action test)
        {
            try
            {
                test();
                Console.WriteLine("PASS " + name);
            }
            catch (Exception exception)
            {
                _failures++;
                Console.Error.WriteLine("FAIL " + name + ": " + exception.Message);
            }
        }

        private static void TestNormalize()
        {
            Rectangle actual = SelectionGeometry.Normalize(new Point(30, 45), new Point(10, 15));
            AssertEqual(new Rectangle(10, 15, 20, 30), actual);
        }

        private static void TestSquareSelection()
        {
            Point actual = SelectionGeometry.ConstrainToSquare(
                new Point(30, 30),
                new Point(80, 50),
                new Rectangle(0, 0, 200, 200));
            AssertEqual(new Point(80, 80), actual);

            actual = SelectionGeometry.ConstrainToSquare(
                new Point(80, 80),
                new Point(30, 50),
                new Rectangle(0, 0, 200, 200));
            AssertEqual(new Point(30, 30), actual);
        }

        private static void TestSquareSelectionBounds()
        {
            Point actual = SelectionGeometry.ConstrainToSquare(
                new Point(180, 160),
                new Point(400, 250),
                new Rectangle(0, 0, 200, 200));
            AssertEqual(new Point(200, 180), actual);
        }

        private static void TestTopmostWindowPriority()
        {
            WindowInfo[] windows =
            {
                new WindowInfo(new IntPtr(11), new Rectangle(10, 10, 50, 50)),
                new WindowInfo(new IntPtr(12), new Rectangle(0, 0, 100, 100))
            };

            WindowInfo actual = WindowTargetResolver.Find(new Point(20, 20), windows);
            AssertEqual(new IntPtr(11), actual.Handle);
        }

        private static void TestNoWindowOutsideTargets()
        {
            WindowInfo[] windows =
            {
                new WindowInfo(new IntPtr(21), new Rectangle(0, 0, 100, 100))
            };

            WindowInfo actual = WindowTargetResolver.Find(new Point(150, 150), windows);
            AssertEqual<WindowInfo>(null, actual);
        }

        private static void TestOverlayConstruction()
        {
            using (CaptureOverlayForm overlay = new CaptureOverlayForm())
            {
                AssertTrue(overlay.ClientSize.Width > 0, "Expected an overlay width.");
                AssertTrue(overlay.ClientSize.Height > 0, "Expected an overlay height.");
            }
        }

        private static void AssertTrue(bool condition, string message)
        {
            if (!condition)
            {
                throw new InvalidOperationException(message);
            }
        }

        private static void AssertEqual<T>(T expected, T actual)
        {
            if (!EqualityComparer<T>.Default.Equals(expected, actual))
            {
                throw new InvalidOperationException("Expected " + expected + ", got " + actual + ".");
            }
        }
    }
}
