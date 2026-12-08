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
            Run("Lines and text are exported and undone in order", TestLineAndTextExport);
            Run("All annotation types can be dragged, cancelled and undone", TestMoveAnnotations);
            Run("Rotation, stroke widths, and undo survive export", TestRotateAndWidth);
            Run("Text resize, formatting, and annotation deletion are undoable", TestTextFormattingAndDelete);
            Run("Reopening text retains its box and supports undo", TestReopenText);
            Run("Lines are grouped and Text is a separate tool", TestMarkupToolbar);
            Run("Extract dispatches independently of the annotation tool", TestExtractButton);
            Run("Recording menu selects the requested audio source", TestRecordingAudioMenu);
            Run("Screenshot and recording shortcuts validate and round-trip", TestHotkeyShortcuts);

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
                string[] requiredButtons = { "Rectangle", "Ellipse", "Pen", "Lines", "Text", "Black", "Red", "Green", "Blue", "Yellow", "Undo", "Copy", "Extract", "Save", "Record", "Cancel" };
#else
                string[] requiredButtons = { "矩形", "椭圆", "画笔", "线条", "文本", "黑色", "红色", "绿色", "蓝色", "黄色", "撤销", "复制", "提取文字", "保存", "录屏", "取消" };
#endif
                HashSet<string> buttonNames = new HashSet<string>();
                foreach (ToolStripItem item in toolbar.Items)
                {
                    buttonNames.Add(item.AccessibleName);
                }
                AssertTrue(buttonNames.IsSupersetOf(requiredButtons), "A requested toolbar control is missing.");
            }
        }

        private static void TestReopenText()
        {
            var marks = new AnnotationLayer();
            var bounds = new Rectangle(30, 20, 90, 40);
            var point = new Point(45, 35);
            marks.AddText(Color.Red, bounds, "Before");
            Rectangle actualBounds;
            string value;
            Color color;
            Font font;
            AssertTrue(marks.TryEditText(point, out actualBounds, out value, out color, out font), "Text should reopen.");
            AssertEqual(bounds, actualBounds);
            AssertEqual("Before", value);
            using (font) { marks.CommitTextEdit(color, actualBounds, "After", font); }
            AssertTrue(marks.TryEditText(point, out actualBounds, out value, out color, out font), "Edited text should reopen.");
            using (font)
            {
                AssertEqual("After", value);
                AssertEqual(bounds, actualBounds);
                AssertEqual(Color.Red, color);
            }
            marks.CancelTextEdit();
            marks.Undo();
            AssertTrue(marks.TryEditText(point, out actualBounds, out value, out color, out font), "Undo should restore text.");
            using (font) { AssertEqual("Before", value); }
            marks.CancelTextEdit();
        }

        private static void TestTextFormattingAndDelete()
        {
            var marks = new AnnotationLayer();
            var crop = new Rectangle(0, 0, 160, 120);
            var grip = new Point(90, 50);
            marks.AddText(Color.Red, new Rectangle(30, 20, 60, 30), "Text");
            AssertTrue(marks.TryBeginResize(grip, crop), "Text bottom corner should resize.");
            marks.EndMove(new Point(125, 76));
            AssertTrue(marks.CanMoveAt(new Point(120, 70)), "Blank space in the enlarged text box should be selectable.");
            marks.Undo();
            AssertTrue(!marks.CanMoveAt(new Point(120, 70)), "Undo should restore the original box size.");

            using (Font original = marks.SelectedTextFont())
            using (var styled = new Font(original.FontFamily, 18, FontStyle.Bold))
            {
                marks.SetSelectedTextFont(styled);
                using (Font actual = marks.SelectedTextFont())
                {
                    AssertEqual(FontStyle.Bold, actual.Style);
                    AssertEqual(18f, actual.SizeInPoints);
                }
                marks.Undo();
                using (Font actual = marks.SelectedTextFont())
                {
                    AssertEqual(original.Style, actual.Style);
                    AssertEqual(original.SizeInPoints, actual.SizeInPoints);
                }
            }

            marks.SetSelectedTextColor(Color.Blue);
            marks.Begin(AnnotationTool.Line, Color.Green, new Point(10, 95));
            marks.End(new Point(100, 95));
            AssertTrue(marks.TryBeginMove(new Point(40, 30)), "An older text mark should be selectable.");
            marks.EndMove(new Point(40, 30));
            AssertTrue(marks.DeleteSelected(), "The selected text should be deleted.");
            AssertTrue(!marks.CanMoveAt(new Point(40, 30)), "Deleted text must no longer be selectable.");
            AssertTrue(marks.CanMoveAt(new Point(40, 95)), "Deleting text must preserve the newer line.");
            marks.Undo();
            AssertTrue(marks.CanMoveAt(new Point(40, 30)), "Undo should restore the deleted text.");
            AssertTrue(marks.TryBeginMove(new Point(40, 95)), "The line should be selectable.");
            marks.EndMove(new Point(40, 95));
            AssertTrue(marks.DeleteSelected(), "The selected line should also be deletable.");
        }

        private static void TestRotateAndWidth()
        {
            var marks = new AnnotationLayer();
            var crop = new Rectangle(0, 0, 150, 130);
            marks.Begin(AnnotationTool.Line, Color.Red, new Point(40, 60), 1);
            marks.End(new Point(100, 60));
            var handle = new Point(70, 38);
            AssertTrue(marks.CanRotateAt(handle, crop), "Expected a rotation handle.");
            AssertTrue(marks.TryBeginRotate(handle, crop), "Rotation gesture should begin on its handle.");
            marks.EndMove(new Point(100, 60));
            AssertTrue(marks.CanMoveAt(new Point(70, 83)), "Rotated stroke should be vertical and selectable.");
            AssertTrue(!marks.CanMoveAt(new Point(93, 60)), "Old horizontal stroke must disappear.");
            marks.Undo();
            AssertTrue(marks.CanMoveAt(new Point(93, 60)), "Undo should restore the original angle.");
            marks.SetSelectedWidth(12);
            using (var background = new Bitmap(150, 130))
            using (Bitmap exported = CaptureOverlayForm.RenderScreenshot(background, crop, marks))
            {
                AssertTrue(exported.GetPixel(70, 65).A > 0, "Export should reflect custom stroke width.");
                AssertEqual(0, (int)exported.GetPixel(handle.X, handle.Y).A);
            }
            marks.Undo();
            using (var background = new Bitmap(150, 130))
            using (Bitmap exported = CaptureOverlayForm.RenderScreenshot(background, crop, marks))
            {
                AssertEqual(0, (int)exported.GetPixel(70, 65).A);
            }

            using (var toolbar = new AnnotationToolbar())
            {
                var menu = (ToolStripDropDownButton)FindToolbarItem(toolbar, UiText.Choose("粗细", "Width"));
                AssertTrue(menu != null, "Width requires its own toolbar button.");
                menu.DropDownItems[0].PerformClick();
                AssertEqual(1f, toolbar.StrokeWidth);
                menu.DropDownItems[1].PerformClick();
                AssertEqual(3f, toolbar.StrokeWidth);
                menu.DropDownItems[2].PerformClick();
                AssertEqual(6f, toolbar.StrokeWidth);
                var host = (ToolStripControlHost)menu.DropDownItems[5];
                ((NumericUpDown)host.Control).Value = 17;
                menu.DropDownItems[6].PerformClick();
                AssertEqual(17f, toolbar.StrokeWidth);
            }
        }

        private static void TestMoveAnnotations()
        {
            AnnotationTool[] tools = { AnnotationTool.Rectangle, AnnotationTool.Ellipse, AnnotationTool.Line,
                AnnotationTool.Arrow, AnnotationTool.Curve, AnnotationTool.Pen, AnnotationTool.Text };
            using (Bitmap screen = new Bitmap(160, 100))
            {
                foreach (AnnotationTool tool in tools)
                {
                    var marks = new AnnotationLayer();
                    Point grab = new Point(30, 20);
                    if (tool == AnnotationTool.Text)
                    {
                        marks.AddText(Color.Red, new Rectangle(21, 12, 50, 27), "Test");
                        grab = new Point(27, 23);
                    }
                    else
                    {
                        marks.Begin(tool, Color.Red, new Point(20, 20));
                        marks.End(new Point(55, tool == AnnotationTool.Rectangle || tool == AnnotationTool.Ellipse ? 45 : 20));
                        if (tool == AnnotationTool.Curve) { marks.CommitCurve(new Point(38, 32)); grab = new Point(38, 32); }
                        if (tool == AnnotationTool.Ellipse) { grab = new Point(38, 20); }
                    }

                    Rectangle crop = new Rectangle(0, 0, 160, 100);
                    using (Bitmap original = CaptureOverlayForm.RenderScreenshot(screen, crop, marks))
                    {
                        AssertTrue(marks.TryBeginMove(grab), "Could not grab " + tool);
                        marks.MoveTo(new Point(grab.X + 65, grab.Y + 10));
                        marks.Cancel();
                        AssertTrue(marks.TryBeginMove(grab), "Cancel did not restore " + tool);
                        Point target = new Point(grab.X + 65, grab.Y + 10);
                        marks.EndMove(target);
                        AssertTrue(!marks.TryBeginMove(grab), "Original location still contains " + tool);
                        AssertTrue(marks.TryBeginMove(target), "New location does not contain " + tool);
                        marks.Cancel();
                        marks.Undo();
                        using (Bitmap restored = CaptureOverlayForm.RenderScreenshot(screen, crop, marks))
                        {
                            for (int y = 0; y < crop.Height; y++)
                            {
                                for (int x = 0; x < crop.Width; x++)
                                {
                                    AssertEqual(original.GetPixel(x, y), restored.GetPixel(x, y));
                                }
                            }
                        }
                        marks.Undo();
                        AssertTrue(!marks.CanUndo, "Undo did not remove the original mark.");
                    }
                }
            }
        }

        private static void TestLineAndTextExport()
        {
            Rectangle selection = new Rectangle(15, 12, 135, 116);
            using (Bitmap screen = new Bitmap(170, 150, PixelFormat.Format24bppRgb))
            {
                using (Graphics graphics = Graphics.FromImage(screen))
                {
                    graphics.Clear(Color.White);
                }

                AnnotationLayer annotations = new AnnotationLayer();
                annotations.Begin(AnnotationTool.Line, Color.Red, new Point(30, 26));
                annotations.End(new Point(95, 26));
                annotations.Begin(AnnotationTool.Arrow, Color.Blue, new Point(32, 47));
                annotations.End(new Point(110, 47));

                Point bend = new Point(75, 63);
                annotations.Begin(AnnotationTool.Curve, Color.Green, new Point(25, 84));
                annotations.End(new Point(125, 84));
                AssertTrue(annotations.HasPendingCurve, "A curve should await its bend after the first drag.");
                annotations.SetCurveBend(bend);
                annotations.CommitCurve(bend);
                AssertTrue(!annotations.HasPendingCurve, "A confirmed bend should complete the curve.");
                annotations.AddText(Color.Black, new Rectangle(32, 93, 107, 30), "文字 Test");

                Rectangle arrowWing = new Rectangle(77, 29, 18, 5);
                Rectangle textArea = new Rectangle(17, 81, 107, 30);
                using (Bitmap crop = CaptureOverlayForm.RenderScreenshot(screen, selection, annotations))
                using (MemoryStream file = new MemoryStream())
                {
                    crop.Save(file, ImageFormat.Png);
                    file.Position = 0;
                    using (Bitmap saved = new Bitmap(file))
                    {
                        AssertEqual(Color.Red.ToArgb(), saved.GetPixel(42, 14).ToArgb());
                        AssertTrue(HasInkIn(saved, arrowWing), "The arrowhead should extend beyond the shaft.");
                        AssertEqual(Color.Green.ToArgb(), saved.GetPixel(bend.X - selection.X, bend.Y - selection.Y).ToArgb());
                        AssertTrue(HasInkIn(saved, textArea), "Text should render within the exported crop.");
                    }
                }
                annotations.Undo();
                using (Bitmap crop = CaptureOverlayForm.RenderScreenshot(screen, selection, annotations))
                {
                    AssertTrue(!HasInkIn(crop, textArea), "Undo should remove only the latest text annotation.");
                    AssertEqual(Color.Green.ToArgb(), crop.GetPixel(bend.X - selection.X, bend.Y - selection.Y).ToArgb());
                }
            }
        }

        private static bool HasInkIn(Bitmap bitmap, Rectangle area)
        {
            for (int y = area.Top; y < area.Bottom; y++)
            {
                for (int x = area.Left; x < area.Right; x++)
                {
                    if (bitmap.GetPixel(x, y).ToArgb() != Color.White.ToArgb())
                    {
                        return true;
                    }
                }
            }
            return false;
        }

        private static void TestMarkupToolbar()
        {
            using (AnnotationToolbar toolbar = new AnnotationToolbar())
            {
                ToolStripDropDownButton lines = FindToolbarItem(toolbar, UiText.Choose("线条", "Lines")) as ToolStripDropDownButton;
                ToolStripButton text = FindToolbarItem(toolbar, UiText.Choose("文本", "Text")) as ToolStripButton;
                AssertTrue(lines != null, "The toolbar should group lines in a single menu.");
                AssertTrue(text != null, "The toolbar should have a separate Text button.");
                AnnotationTool[] tools = { AnnotationTool.Arrow, AnnotationTool.Line, AnnotationTool.Curve };
                AssertEqual(tools.Length, lines.DropDownItems.Count);
                for (int i = 0; i < tools.Length; i++)
                {
                    lines.DropDownItems[i].PerformClick();
                    AssertEqual(tools[i], toolbar.SelectedTool);
                    AssertTrue(((ToolStripMenuItem)lines.DropDownItems[i]).Checked, "The current line tool should be checked.");
                }
                text.PerformClick();
                AssertTrue(text.Checked, "The Text button should indicate when it is active.");
                AssertEqual(AnnotationTool.Text, toolbar.SelectedTool);
            }
        }

        private static void TestExtractButton()
        {
            using (AnnotationToolbar toolbar = new AnnotationToolbar())
            {
                ToolStripButton extract = FindToolbarItem(toolbar, UiText.Choose("提取文字", "Extract")) as ToolStripButton;
                AssertTrue(extract != null, "An independent Extract button is required.");
                bool requested = false;
                toolbar.ExtractRequested += delegate { requested = true; };
                extract.PerformClick();
                AssertTrue(requested, "Extract must request text recognition.");
                AssertEqual(AnnotationTool.Rectangle, toolbar.SelectedTool);
            }
        }

        private static ToolStripItem FindToolbarItem(AnnotationToolbar toolbar, string label)
        {
            foreach (ToolStripItem item in toolbar.Items)
            {
                if (item.AccessibleName == label)
                {
                    return item;
                }
            }
            return null;
        }

        private static void TestRecordingAudioMenu()
        {
            using (AnnotationToolbar toolbar = new AnnotationToolbar())
            {
                ToolStripDropDownButton record = FindToolbarItem(toolbar, UiText.Choose("录屏", "Record")) as ToolStripDropDownButton;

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

        private static void TestHotkeyShortcuts()
        {
            AssertEqual(1u, HotkeyShortcut.DefaultCapture.Modifiers);
            AssertEqual(5u, HotkeyShortcut.DefaultRecording.Modifiers);
            AssertEqual((uint)Keys.W, HotkeyShortcut.DefaultCapture.VirtualKey);

            HotkeyShortcut shortcut;
            AssertTrue(HotkeyShortcut.TryCreate(Keys.Control | Keys.Shift | Keys.K, out shortcut), "A valid chord should be accepted.");
            AssertEqual(6u, shortcut.Modifiers);
            AssertEqual((uint)Keys.K, shortcut.VirtualKey);
            HotkeyShortcut stored;
            AssertTrue(HotkeyShortcut.TryParse(shortcut.Serialize(), out stored), "A stored chord should parse.");
            AssertEqual(shortcut, stored);
            AssertTrue(!HotkeyShortcut.TryCreate(Keys.W, out shortcut), "A chord needs a modifier.");
            AssertTrue(!HotkeyShortcut.TryCreate(Keys.Control | Keys.ControlKey, out shortcut), "Modifier-only chords are invalid.");
            AssertTrue(!HotkeyShortcut.TryParse("invalid", out shortcut), "Unsupported saved values should be rejected.");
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
