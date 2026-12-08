using System;
using System.Collections.Generic;
using System.Drawing;
using System.Drawing.Imaging;
using System.IO;
using System.Reflection;
using System.Windows.Forms;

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
            Run("Completing a selection keeps the annotation toolbar open", TestSelectionOpensEditor);
            Run("PNG includes annotations inside the crop", TestAnnotationExport);
            Run("Recording menu selects the requested audio source", TestRecordingAudioMenu);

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

        private static void TestAnnotationExport()
        {
            using (Bitmap screen = new Bitmap(100, 80, PixelFormat.Format24bppRgb))
            {
                using (Graphics graphics = Graphics.FromImage(screen))
                {
                    graphics.Clear(Color.White);
                }

                AnnotationLayer annotations = new AnnotationLayer();
                annotations.Begin(AnnotationTool.Rectangle, Color.Red, new Point(20, 25));
                annotations.End(new Point(40, 40));
                annotations.Begin(AnnotationTool.Ellipse, Color.Lime, new Point(45, 25));
                annotations.End(new Point(65, 45));
                annotations.Begin(AnnotationTool.Pen, Color.Blue, new Point(25, 50));
                annotations.Extend(new Point(40, 52));
                annotations.End(new Point(55, 52));
                annotations.Begin(AnnotationTool.Pen, Color.Black, new Point(19, 60));
                annotations.End(new Point(59, 60));
                annotations.Undo();

                using (Bitmap crop = CaptureOverlayForm.RenderScreenshot(screen, new Rectangle(15, 20, 60, 45), annotations))
                using (MemoryStream file = new MemoryStream())
                {
                    crop.Save(file, ImageFormat.Png);
                    file.Position = 0;
                    using (Bitmap saved = new Bitmap(file))
                    {
                        AssertEqual(new Size(60, 45), saved.Size);
                        AssertEqual(Color.Red.ToArgb(), saved.GetPixel(15, 5).ToArgb());
                        AssertEqual(Color.Lime.ToArgb(), saved.GetPixel(40, 5).ToArgb());
                        AssertEqual(Color.Blue.ToArgb(), saved.GetPixel(30, 32).ToArgb());
                        AssertEqual(Color.White.ToArgb(), saved.GetPixel(8, 40).ToArgb());
                    }
                }
            }
        }

        private static void TestSelectionOpensEditor()
        {
            using (CaptureOverlayForm overlay = new CaptureOverlayForm())
            {
                SendMouse(overlay, "OnMouseDown", new Point(25, 30));
                SendMouse(overlay, "OnMouseMove", new Point(250, 180));
                SendMouse(overlay, "OnMouseUp", new Point(250, 180));

                AssertTrue(!overlay.IsDisposed, "Selecting a region should leave the overlay open.");
                AnnotationToolbar toolbar = overlay.Controls[0] as AnnotationToolbar;
                AssertTrue(toolbar != null, "The overlay should expose the annotation toolbar.");
                AssertEqual(AnnotationTool.Rectangle, toolbar.SelectedTool);

#if MINISNIPY_ENGLISH
                string[] requiredButtons = { "Rectangle", "Ellipse", "Pen", "Black", "Red", "Green", "Blue", "Yellow", "Undo", "Copy", "Save", "Record", "Cancel" };
#else
                string[] requiredButtons = { "矩形", "椭圆", "画笔", "黑色", "红色", "绿色", "蓝色", "黄色", "撤销", "复制", "保存", "录屏", "取消" };
#endif
                HashSet<string> buttonNames = new HashSet<string>();
                foreach (ToolStripItem item in toolbar.Items)
                {
                    buttonNames.Add(item.AccessibleName);
                }
                AssertTrue(buttonNames.IsSupersetOf(requiredButtons), "A requested toolbar control is missing.");
            }
        }

        private static void TestRecordingAudioMenu()
        {
            using (AnnotationToolbar toolbar = new AnnotationToolbar())
            {
                ToolStripDropDownButton record = null;
                foreach (ToolStripItem item in toolbar.Items)
                {
                    if (item is ToolStripDropDownButton)
                    {
                        record = (ToolStripDropDownButton)item;
                        break;
                    }
                }

                AssertTrue(record != null, "The toolbar should offer recording.");
                RecordingAudio[] expected = { RecordingAudio.System, RecordingAudio.Microphone, RecordingAudio.SystemAndMicrophone, RecordingAudio.None };
                AssertEqual(expected.Length, record.DropDownItems.Count);
                List<RecordingAudio> selections = new List<RecordingAudio>();
                toolbar.RecordingRequested += selections.Add;
                for (int i = 0; i < expected.Length; i++)
                {
                    record.DropDownItems[i].PerformClick();
                    AssertEqual(i + 1, selections.Count);
                    AssertEqual(expected[i], selections[i]);
                }
            }
        }

        private static void SendMouse(CaptureOverlayForm overlay, string methodName, Point point)
        {
            MethodInfo mouseHandler = typeof(CaptureOverlayForm).GetMethod(methodName, BindingFlags.Instance | BindingFlags.NonPublic);
            mouseHandler.Invoke(overlay, new object[] { new MouseEventArgs(MouseButtons.Left, 1, point.X, point.Y, 0) });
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
