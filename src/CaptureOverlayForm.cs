using System;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Drawing.Imaging;
using System.Runtime.InteropServices;
using System.Threading;
using System.Windows.Forms;

namespace MiniSnip
{
    internal sealed class CaptureOverlayForm : Form
    {
        private const int DragThreshold = 4;
        private const string ToolbarTitle = "MiniSnip";
        private const string ToolbarHint = "Drag a region  |  Click window";
        private const string WindowLabel = "Click to copy";

        private readonly Rectangle _screenBounds;
        private readonly Bitmap _screenBitmap;
        private readonly WindowInfo[] _windows;
        private readonly Font _titleFont;
        private readonly Font _hintFont;
        private readonly Font _labelFont;
        private readonly SolidBrush _shadeBrush;
        private readonly SolidBrush _panelBrush;
        private readonly SolidBrush _hintTextBrush;
        private readonly SolidBrush _mutedTextBrush;
        private readonly SolidBrush _accentBrush;
        private readonly SolidBrush _shortcutBrush;
        private readonly SolidBrush _selectionLabelBrush;
        private readonly Pen _selectionBorderPen;
        private readonly Pen _windowBorderPen;
        private readonly Pen _panelBorderPen;
        private readonly Rectangle _hintBounds;
        private readonly GraphicsPath _hintPath;
        private readonly GraphicsPath _dynamicPillPath;
        private readonly Matrix _identityMatrix;
        private readonly Rectangle _shiftShortcutBounds;
        private readonly Rectangle _escapeShortcutBounds;
        private readonly int _windowLabelWidth;

        private Point _dragStart;
        private Point _dragCurrent;
        private bool _dragging;
        private bool _hasDragged;
        private WindowInfo _hoverWindow;
        private WindowInfo _mouseDownWindow;
        private Rectangle _cachedSelectionLabelSelection;
        private bool _cachedSelectionLabelSquareMode;
        private string _cachedSelectionLabel;
        private Rectangle _cachedSelectionLabelBounds;
        private bool _hasCachedSelectionLabel;

        internal CaptureOverlayForm()
        {
            _screenBounds = SystemInformation.VirtualScreen;
            _screenBitmap = CaptureScreen(_screenBounds);
            _windows = WindowTargetDetector.Detect(_screenBounds);

            _titleFont = new Font("Segoe UI Semibold", 9.5f, FontStyle.Bold);
            _hintFont = new Font("Segoe UI", 9f, FontStyle.Regular);
            _labelFont = new Font("Segoe UI Semibold", 8.5f, FontStyle.Bold);
            _shadeBrush = new SolidBrush(Color.FromArgb(84, 0, 0, 0));
            _panelBrush = new SolidBrush(Color.FromArgb(174, 15, 20, 30));
            _hintTextBrush = new SolidBrush(Color.FromArgb(245, 255, 255, 255));
            _mutedTextBrush = new SolidBrush(Color.FromArgb(235, 211, 219, 231));
            _accentBrush = new SolidBrush(Color.FromArgb(255, 104, 207, 255));
            _shortcutBrush = new SolidBrush(Color.FromArgb(118, 62, 75, 95));
            _selectionLabelBrush = new SolidBrush(Color.FromArgb(212, 20, 27, 38));
            _selectionBorderPen = new Pen(Color.FromArgb(255, 92, 196, 255), 2);
            _windowBorderPen = new Pen(Color.FromArgb(255, 255, 188, 82), 2);
            _panelBorderPen = new Pen(Color.FromArgb(105, 132, 150, 178), 1);

            FormBorderStyle = FormBorderStyle.None;
            StartPosition = FormStartPosition.Manual;
            Bounds = _screenBounds;
            TopMost = true;
            ShowInTaskbar = false;
            KeyPreview = true;
            DoubleBuffered = true;
            Cursor = Cursors.Cross;
            _hintBounds = CreateHintBounds(ClientSize);
            _hintPath = new GraphicsPath();
            ResetRoundedRectanglePath(_hintPath, _hintBounds, _hintBounds.Height / 2);
            _dynamicPillPath = new GraphicsPath();
            _identityMatrix = new Matrix();
            _windowLabelWidth = MeasureLabelWidth(WindowLabel) + 18;
            int escapeWidth = MeasureLabelWidth("Esc") + 18;
            int shiftWidth = MeasureLabelWidth("Shift 1:1") + 18;
            int shortcutTop = _hintBounds.Top + 12;
            int escapeLeft = _hintBounds.Right - 14 - escapeWidth;
            int shiftLeft = escapeLeft - 8 - shiftWidth;
            _shiftShortcutBounds = new Rectangle(shiftLeft, shortcutTop, shiftWidth, 22);
            _escapeShortcutBounds = new Rectangle(escapeLeft, shortcutTop, escapeWidth, 22);
        }

        protected override void OnShown(EventArgs eventArgs)
        {
            base.OnShown(eventArgs);
            Focus();
        }

        protected override void OnPaint(PaintEventArgs eventArgs)
        {
            base.OnPaint(eventArgs);
            Graphics graphics = eventArgs.Graphics;
            RectangleF[] paintScans = graphics.Clip.GetRegionScans(_identityMatrix);
            if (paintScans.Length == 0)
            {
                return;
            }

            bool hasSelection = _dragging && _hasDragged;
            Rectangle selection = hasSelection ? GetSelectionRectangle() : Rectangle.Empty;
            for (int index = 0; index < paintScans.Length; index++)
            {
                Rectangle paintBounds = Rectangle.Intersect(
                    ClientRectangle,
                    Rectangle.Ceiling(paintScans[index]));
                if (paintBounds.IsEmpty)
                {
                    continue;
                }

                graphics.DrawImage(_screenBitmap, paintBounds, paintBounds, GraphicsUnit.Pixel);
                graphics.FillRectangle(_shadeBrush, paintBounds);

                if (hasSelection)
                {
                    Rectangle visibleSelection = Rectangle.Intersect(selection, paintBounds);
                    if (!visibleSelection.IsEmpty)
                    {
                        graphics.DrawImage(
                            _screenBitmap,
                            visibleSelection,
                            visibleSelection,
                            GraphicsUnit.Pixel);
                    }
                }
            }

            if (hasSelection)
            {
                if (IntersectsBorder(paintScans, selection))
                {
                    DrawBorder(graphics, _selectionBorderPen, selection);
                }

                Rectangle selectionLabelBounds = GetSelectionLabelBounds(
                    selection,
                    IsSquareSelectionActive());
                if (Intersects(paintScans, selectionLabelBounds))
                {
                    DrawSelectionLabel(graphics, selection);
                }
            }
            else if (_hoverWindow != null)
            {
                Rectangle hoverBounds = ScreenToClient(_hoverWindow.Bounds);
                if (IntersectsBorder(paintScans, hoverBounds))
                {
                    DrawBorder(graphics, _windowBorderPen, hoverBounds);
                }

                Rectangle targetLabelBounds = GetTargetLabelBounds(hoverBounds);
                if (Intersects(paintScans, targetLabelBounds))
                {
                    DrawTargetLabel(graphics, targetLabelBounds);
                }
            }

            if (Intersects(paintScans, _hintBounds))
            {
                DrawHint(graphics);
            }
        }

        protected override void OnMouseDown(MouseEventArgs eventArgs)
        {
            base.OnMouseDown(eventArgs);
            if (eventArgs.Button != MouseButtons.Left)
            {
                return;
            }

            _dragStart = ClampToClient(eventArgs.Location);
            _dragCurrent = _dragStart;
            _dragging = true;
            _hasDragged = false;
            _mouseDownWindow = _hoverWindow;
        }

        protected override void OnMouseMove(MouseEventArgs eventArgs)
        {
            base.OnMouseMove(eventArgs);

            if (_dragging)
            {
                bool squareMode = IsSquareSelectionActive();
                Rectangle previousSelection = _hasDragged
                    ? GetSelectionRectangle()
                    : Rectangle.Empty;
                bool wasDraggingSelection = _hasDragged;
                _dragCurrent = ClampToClient(eventArgs.Location);
                _hasDragged = _hasDragged
                    || Math.Abs(_dragCurrent.X - _dragStart.X) >= DragThreshold
                    || Math.Abs(_dragCurrent.Y - _dragStart.Y) >= DragThreshold;
                Rectangle currentSelection = _hasDragged
                    ? GetSelectionRectangle()
                    : Rectangle.Empty;
                if (previousSelection != currentSelection)
                {
                    InvalidateSelectionTransition(previousSelection, currentSelection, squareMode, squareMode);
                }

                if (!wasDraggingSelection && _hasDragged)
                {
                    InvalidateWindow(_hoverWindow);
                }
                return;
            }

            WindowInfo nextWindow = WindowTargetResolver.Find(
                ClientToScreen(eventArgs.Location),
                _windows);

            if (!AreSameWindow(_hoverWindow, nextWindow))
            {
                InvalidateWindow(_hoverWindow);
                InvalidateWindow(nextWindow);
                _hoverWindow = nextWindow;
            }
        }

        protected override void OnMouseUp(MouseEventArgs eventArgs)
        {
            base.OnMouseUp(eventArgs);
            if (eventArgs.Button != MouseButtons.Left || !_dragging)
            {
                return;
            }

            _dragCurrent = ClampToClient(eventArgs.Location);

            if (_hasDragged)
            {
                Rectangle selection = GetSelectionRectangle();
                if (selection.Width > 1 && selection.Height > 1)
                {
                    CopyClientRectangleToClipboard(selection);
                }

                Close();
                return;
            }

            WindowInfo clickedWindow = WindowTargetResolver.Find(
                ClientToScreen(eventArgs.Location),
                _windows);
            if (_mouseDownWindow != null && AreSameWindow(_mouseDownWindow, clickedWindow))
            {
                CopyScreenRectangleToClipboard(clickedWindow.Bounds);
            }

            Close();
        }

        protected override void OnKeyDown(KeyEventArgs eventArgs)
        {
            base.OnKeyDown(eventArgs);
            if (eventArgs.KeyCode == Keys.Escape)
            {
                Close();
                return;
            }

            if (eventArgs.KeyCode == Keys.ShiftKey && _dragging)
            {
                InvalidateSquareModeTransition();
            }
        }

        protected override void OnKeyUp(KeyEventArgs eventArgs)
        {
            base.OnKeyUp(eventArgs);
            if (eventArgs.KeyCode == Keys.ShiftKey && _dragging)
            {
                InvalidateSquareModeTransition();
            }
        }

        protected override void Dispose(bool disposing)
        {
            if (disposing)
            {
                _screenBitmap.Dispose();
                _titleFont.Dispose();
                _hintFont.Dispose();
                _labelFont.Dispose();
                _shadeBrush.Dispose();
                _panelBrush.Dispose();
                _hintTextBrush.Dispose();
                _mutedTextBrush.Dispose();
                _accentBrush.Dispose();
                _shortcutBrush.Dispose();
                _selectionLabelBrush.Dispose();
                _selectionBorderPen.Dispose();
                _windowBorderPen.Dispose();
                _panelBorderPen.Dispose();
                _hintPath.Dispose();
                _dynamicPillPath.Dispose();
                _identityMatrix.Dispose();
            }

            base.Dispose(disposing);
        }

        private static Bitmap CaptureScreen(Rectangle screenBounds)
        {
            Bitmap screenshot = new Bitmap(
                screenBounds.Width,
                screenBounds.Height,
                PixelFormat.Format24bppRgb);

            using (Graphics graphics = Graphics.FromImage(screenshot))
            {
                graphics.CopyFromScreen(screenBounds.Location, Point.Empty, screenBounds.Size);
            }

            return screenshot;
        }

        private Rectangle GetSelectionRectangle()
        {
            Point current = IsSquareSelectionActive()
                ? SelectionGeometry.ConstrainToSquare(_dragStart, _dragCurrent, ClientRectangle)
                : _dragCurrent;
            return SelectionGeometry.Normalize(_dragStart, current);
        }

        private void CopyClientRectangleToClipboard(Rectangle clientBounds)
        {
            CopyScreenRectangleToClipboard(new Rectangle(
                _screenBounds.Left + clientBounds.Left,
                _screenBounds.Top + clientBounds.Top,
                clientBounds.Width,
                clientBounds.Height));
        }

        private void CopyScreenRectangleToClipboard(Rectangle screenBounds)
        {
            Rectangle clippedBounds = Rectangle.Intersect(screenBounds, _screenBounds);
            if (clippedBounds.Width <= 1 || clippedBounds.Height <= 1)
            {
                return;
            }

            Rectangle bitmapBounds = new Rectangle(
                clippedBounds.Left - _screenBounds.Left,
                clippedBounds.Top - _screenBounds.Top,
                clippedBounds.Width,
                clippedBounds.Height);

            using (Bitmap selectedImage = _screenBitmap.Clone(bitmapBounds, _screenBitmap.PixelFormat))
            {
                SetClipboardImageWithRetry(selectedImage);
            }
        }

        private static void SetClipboardImageWithRetry(Image image)
        {
            for (int attempt = 0; attempt < 4; attempt++)
            {
                try
                {
                    Clipboard.SetImage(image);
                    return;
                }
                catch (ExternalException)
                {
                    if (attempt == 3)
                    {
                        throw;
                    }

                    Thread.Sleep(35);
                }
            }
        }

        private Point ClampToClient(Point point)
        {
            return new Point(
                Math.Max(ClientRectangle.Left, Math.Min(ClientRectangle.Right, point.X)),
                Math.Max(ClientRectangle.Top, Math.Min(ClientRectangle.Bottom, point.Y)));
        }

        private Point ClientToScreen(Point clientPoint)
        {
            return new Point(_screenBounds.Left + clientPoint.X, _screenBounds.Top + clientPoint.Y);
        }

        private Rectangle ScreenToClient(Rectangle screenRectangle)
        {
            return new Rectangle(
                screenRectangle.Left - _screenBounds.Left,
                screenRectangle.Top - _screenBounds.Top,
                screenRectangle.Width,
                screenRectangle.Height);
        }

        private static bool AreSameWindow(WindowInfo first, WindowInfo second)
        {
            return first == null
                ? second == null
                : second != null && first.Handle == second.Handle;
        }

        private static void DrawBorder(Graphics graphics, Pen pen, Rectangle bounds)
        {
            if (bounds.Width <= 0 || bounds.Height <= 0)
            {
                return;
            }

            graphics.DrawRectangle(
                pen,
                bounds.Left,
                bounds.Top,
                Math.Max(0, bounds.Width - 1),
                Math.Max(0, bounds.Height - 1));
        }

        private void DrawHint(Graphics graphics)
        {
            SmoothingMode previousSmoothingMode = graphics.SmoothingMode;
            graphics.SmoothingMode = SmoothingMode.AntiAlias;
            graphics.FillPath(_panelBrush, _hintPath);
            graphics.DrawPath(_panelBorderPen, _hintPath);
            graphics.FillEllipse(
                _accentBrush,
                new Rectangle(_hintBounds.Left + 15, _hintBounds.Top + ((_hintBounds.Height - 6) / 2), 6, 6));
            graphics.SmoothingMode = previousSmoothingMode;

            int titleLeft = _hintBounds.Left + 29;
            graphics.DrawString(ToolbarTitle, _titleFont, _hintTextBrush, titleLeft, _hintBounds.Top + 13);
            int separatorLeft = titleLeft + (int)Math.Ceiling(graphics.MeasureString(ToolbarTitle, _titleFont).Width) + 10;
            graphics.DrawLine(
                _panelBorderPen,
                separatorLeft,
                _hintBounds.Top + 11,
                separatorLeft,
                _hintBounds.Bottom - 11);
            graphics.DrawString(ToolbarHint, _hintFont, _mutedTextBrush, separatorLeft + 11, _hintBounds.Top + 14);

            DrawPill(graphics, _shiftShortcutBounds, "Shift 1:1", _shortcutBrush);
            DrawPill(graphics, _escapeShortcutBounds, "Esc", _shortcutBrush);
        }

        private void DrawTargetLabel(Graphics graphics, Rectangle labelBounds)
        {
            DrawPill(graphics, labelBounds, WindowLabel, _panelBrush);
        }

        private void DrawSelectionLabel(Graphics graphics, Rectangle selection)
        {
            string label;
            Rectangle labelBounds;
            GetSelectionLabelLayout(selection, IsSquareSelectionActive(), out label, out labelBounds);
            DrawPill(graphics, labelBounds, label, _selectionLabelBrush);
        }

        private void InvalidateSelectionTransition(
            Rectangle previous,
            Rectangle current,
            bool previousSquareMode,
            bool currentSquareMode)
        {
            InvalidateRectangleDifference(previous, current);
            InvalidateRectangleDifference(current, previous);
            InvalidateBorder(previous, 3);
            InvalidateBorder(current, 3);
            InvalidateClientRectangle(GetSelectionLabelBounds(previous, previousSquareMode));
            InvalidateClientRectangle(GetSelectionLabelBounds(current, currentSquareMode));
        }

        private void InvalidateSquareModeTransition()
        {
            Rectangle freeSelection = SelectionGeometry.Normalize(_dragStart, _dragCurrent);
            Rectangle squareSelection = SelectionGeometry.Normalize(
                _dragStart,
                SelectionGeometry.ConstrainToSquare(_dragStart, _dragCurrent, ClientRectangle));
            InvalidateSelectionTransition(freeSelection, squareSelection, false, true);
        }

        private void InvalidateWindow(WindowInfo window)
        {
            if (window == null)
            {
                return;
            }

            Rectangle bounds = ScreenToClient(window.Bounds);
            bounds.Inflate(3, 3);
            InvalidateClientRectangle(bounds);
        }

        private void InvalidateBorder(Rectangle bounds, int padding)
        {
            if (bounds.IsEmpty)
            {
                return;
            }

            Rectangle expanded = bounds;
            expanded.Inflate(padding, padding);
            int thickness = padding + 3;
            InvalidateClientRectangle(new Rectangle(expanded.Left, expanded.Top, expanded.Width, thickness));
            InvalidateClientRectangle(new Rectangle(expanded.Left, expanded.Bottom - thickness, expanded.Width, thickness));
            InvalidateClientRectangle(new Rectangle(expanded.Left, expanded.Top, thickness, expanded.Height));
            InvalidateClientRectangle(new Rectangle(expanded.Right - thickness, expanded.Top, thickness, expanded.Height));
        }

        private void InvalidateRectangleDifference(Rectangle source, Rectangle excluded)
        {
            if (source.IsEmpty)
            {
                return;
            }

            Rectangle intersection = Rectangle.Intersect(source, excluded);
            if (intersection.IsEmpty)
            {
                InvalidateClientRectangle(source);
                return;
            }

            InvalidateClientRectangle(Rectangle.FromLTRB(source.Left, source.Top, source.Right, intersection.Top));
            InvalidateClientRectangle(Rectangle.FromLTRB(source.Left, intersection.Bottom, source.Right, source.Bottom));
            InvalidateClientRectangle(Rectangle.FromLTRB(source.Left, intersection.Top, intersection.Left, intersection.Bottom));
            InvalidateClientRectangle(Rectangle.FromLTRB(intersection.Right, intersection.Top, source.Right, intersection.Bottom));
        }

        private void InvalidateClientRectangle(Rectangle bounds)
        {
            Rectangle clippedBounds = Rectangle.Intersect(ClientRectangle, bounds);
            if (!clippedBounds.IsEmpty)
            {
                Invalidate(clippedBounds);
            }
        }

        private Rectangle CreateHintBounds(Size clientSize)
        {
            int width = Math.Min(590, Math.Max(1, clientSize.Width - 28));
            return new Rectangle(Math.Max(14, (clientSize.Width - width) / 2), 14, width, 46);
        }

        private Rectangle GetTargetLabelBounds(Rectangle bounds)
        {
            int width = _windowLabelWidth;
            int height = 25;
            int left = Math.Max(4, Math.Min(ClientSize.Width - width - 4, bounds.Left + 8));
            int top = bounds.Top + 8;
            if (top + height > ClientSize.Height - 4)
            {
                top = Math.Max(4, bounds.Bottom - height - 8);
            }

            return new Rectangle(left, top, width, height);
        }

        private Rectangle GetSelectionLabelBounds(Rectangle selection, bool squareMode)
        {
            string label;
            Rectangle bounds;
            GetSelectionLabelLayout(selection, squareMode, out label, out bounds);
            return bounds;
        }

        private void GetSelectionLabelLayout(
            Rectangle selection,
            bool squareMode,
            out string label,
            out Rectangle bounds)
        {
            if (selection.IsEmpty)
            {
                label = string.Empty;
                bounds = Rectangle.Empty;
                return;
            }

            if (_hasCachedSelectionLabel
                && _cachedSelectionLabelSelection == selection
                && _cachedSelectionLabelSquareMode == squareMode)
            {
                label = _cachedSelectionLabel;
                bounds = _cachedSelectionLabelBounds;
                return;
            }

            label = selection.Width + " x " + selection.Height + (squareMode ? "  |  1:1" : string.Empty);
            int width = MeasureLabelWidth(label) + 18;
            const int height = 25;
            int left = Math.Max(4, Math.Min(ClientSize.Width - width - 4, selection.Right - width));
            int top = selection.Bottom + 8;
            if (top + height > ClientSize.Height - 4)
            {
                top = Math.Max(4, selection.Top - height - 8);
            }

            bounds = new Rectangle(left, top, width, height);
            _cachedSelectionLabelSelection = selection;
            _cachedSelectionLabelSquareMode = squareMode;
            _cachedSelectionLabel = label;
            _cachedSelectionLabelBounds = bounds;
            _hasCachedSelectionLabel = true;
        }

        private int MeasureLabelWidth(string text)
        {
            return TextRenderer.MeasureText(
                text,
                _labelFont,
                Size.Empty,
                TextFormatFlags.NoPadding).Width;
        }

        private void DrawPill(Graphics graphics, Rectangle bounds, string text, Brush backgroundBrush)
        {
            SmoothingMode previousSmoothingMode = graphics.SmoothingMode;
            graphics.SmoothingMode = SmoothingMode.AntiAlias;
            ResetRoundedRectanglePath(_dynamicPillPath, bounds, bounds.Height / 2);
            graphics.FillPath(backgroundBrush, _dynamicPillPath);
            graphics.SmoothingMode = previousSmoothingMode;
            graphics.DrawString(text, _labelFont, _hintTextBrush, bounds.Left + 9, bounds.Top + 5);
        }

        private static bool Intersects(RectangleF[] paintScans, Rectangle bounds)
        {
            for (int index = 0; index < paintScans.Length; index++)
            {
                if (paintScans[index].IntersectsWith(bounds))
                {
                    return true;
                }
            }

            return false;
        }

        private static bool IntersectsBorder(RectangleF[] paintScans, Rectangle bounds)
        {
            const int padding = 3;
            const int thickness = padding + 3;
            Rectangle expanded = bounds;
            expanded.Inflate(padding, padding);

            Rectangle top = new Rectangle(expanded.Left, expanded.Top, expanded.Width, thickness);
            Rectangle bottom = new Rectangle(expanded.Left, expanded.Bottom - thickness, expanded.Width, thickness);
            Rectangle left = new Rectangle(expanded.Left, expanded.Top, thickness, expanded.Height);
            Rectangle right = new Rectangle(expanded.Right - thickness, expanded.Top, thickness, expanded.Height);
            return Intersects(paintScans, top)
                || Intersects(paintScans, bottom)
                || Intersects(paintScans, left)
                || Intersects(paintScans, right);
        }

        private static bool IsSquareSelectionActive()
        {
            return (ModifierKeys & Keys.Shift) == Keys.Shift;
        }

        private static void ResetRoundedRectanglePath(GraphicsPath path, Rectangle bounds, int radius)
        {
            int diameter = radius * 2;
            Rectangle arc = new Rectangle(bounds.Location, new Size(diameter, diameter));

            path.Reset();
            path.AddArc(arc, 180, 90);
            arc.X = bounds.Right - diameter;
            path.AddArc(arc, 270, 90);
            arc.Y = bounds.Bottom - diameter;
            path.AddArc(arc, 0, 90);
            arc.X = bounds.Left;
            path.AddArc(arc, 90, 90);
            path.CloseFigure();
        }
    }
}
