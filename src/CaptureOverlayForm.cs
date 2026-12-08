using System;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Drawing.Imaging;
using System.IO;
using System.Runtime.InteropServices;
using System.Threading;
using System.Windows.Forms;

namespace MiniSnip
{
    internal sealed partial class CaptureOverlayForm : Form
    {
        private const int DragThreshold = 4;
        private static readonly string ToolbarHint = UiText.Choose("拖动框选区域，或单击选中窗口", "Drag to select or click a window");
        private static readonly string WindowLabel = UiText.Choose("单击选中窗口", "Click to select this window");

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
        private static readonly Cursor RotationCursor = CreateRotationCursor();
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
        private Rectangle _lockedSelection;
        private bool _recordingMode;
        private Rectangle _annotationHintBounds;
        private string _annotationHint;

        internal event Action<Rectangle, string, RecordingAudio> RecordingRequested;
        internal string SaveDirectory { get; set; }
        private readonly AnnotationLayer _annotations = new AnnotationLayer();
        private AnnotationToolbar _annotationToolbar;

        internal CaptureOverlayForm() : this(null)
        {
        }

        internal CaptureOverlayForm(string saveDirectory)
        {
            SaveDirectory = saveDirectory;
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
            Text = UiText.AppName;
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

        internal void SetRecordingMode(bool recording)
        {
            _recordingMode = recording;
            if (recording)
            {
                ShowRequestedRecordingMenu();
            }
            else if (_annotationToolbar != null)
            {
                _annotationToolbar.HideRecordingMenu();
            }
        }

        private void ShowRequestedRecordingMenu()
        {
            if (_recordingMode && _annotationToolbar != null)
            {
                BeginInvoke((MethodInvoker)delegate
                {
                    if (!IsDisposed && Visible && _recordingMode)
                    {
                        _annotationToolbar.ShowRecordingMenu();
                    }
                });
            }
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

            bool editing = !_lockedSelection.IsEmpty;
            bool hasSelection = editing || (_dragging && _hasDragged);
            Rectangle selection = editing
                ? _lockedSelection
                : hasSelection ? GetSelectionRectangle() : Rectangle.Empty;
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

                if (editing)
                {
                    GraphicsState state = graphics.Save();
                    graphics.SetClip(selection, CombineMode.Intersect);
                    _annotations.Draw(graphics);
                    if (HasTextEditor) { DrawTextEditorFrame(graphics); }
                    else { _annotations.DrawSelection(graphics, selection); }
                    graphics.Restore(state);
                }
                else if (Intersects(paintScans, GetSelectionLabelBounds(selection, IsSquareSelectionActive())))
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

            if (!editing && Intersects(paintScans, _hintBounds))
            {
                DrawHint(graphics);
            }
            if (_annotationHint != null && Intersects(paintScans, _annotationHintBounds))
            {
                DrawPill(graphics, _annotationHintBounds, _annotationHint, _selectionLabelBrush);
            }
        }

        protected override void OnMouseDown(MouseEventArgs eventArgs)
        {
            base.OnMouseDown(eventArgs);
            if (eventArgs.Button != MouseButtons.Left)
            {
                return;
            }

            if (!_lockedSelection.IsEmpty)
            {
                if (HasTextEditor)
                {
                    if (!TryBeginTextDrag(eventArgs.Location))
                    {
                        CommitTextEditor();
                        UpdateAnnotationUi();
                    }
                    return;
                }
                if (!_lockedSelection.Contains(eventArgs.Location))
                {
                    return;
                }
                if (_annotations.HasPendingCurve)
                {
                    _annotations.CommitCurve(eventArgs.Location);
                    UpdateAnnotationUi();
                }
                else if (eventArgs.Clicks == 2 && ReopenTextEditor(eventArgs.Location))
                {
                    return;
                }
                else if (_annotations.TryBeginResize(eventArgs.Location, _lockedSelection))
                {
                    Capture = true;
                    Cursor = ResizeCursor(_annotations.ResizeCornerAt(eventArgs.Location, _lockedSelection));
                }
                else if (_annotations.TryBeginRotate(eventArgs.Location, _lockedSelection))
                {
                    Capture = true;
                    Cursor = RotationCursor;
                }
                else if (_annotations.TryBeginMove(eventArgs.Location))
                {
                    Capture = true;
                    Cursor = Cursors.SizeAll;
                    _annotationToolbar.CanFormatText = _annotations.HasSelectedText;
                    Invalidate(_lockedSelection);
                }
                else if (_annotationToolbar.SelectedTool == AnnotationTool.Text)
                {
                    OpenTextEditor(eventArgs.Location);
                }
                else
                {
                    _annotations.Begin(_annotationToolbar.SelectedTool, _annotationToolbar.SelectedColor, eventArgs.Location, _annotationToolbar.StrokeWidth);
                    Capture = true;
                    UpdateAnnotationUi();
                }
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

            if (!_lockedSelection.IsEmpty)
            {
                if (_draggingText)
                {
                    DragTextEditor(eventArgs.Location);
                }
                else if (_annotations.IsMoving)
                {
                    _annotations.MoveTo(_annotations.IsRotating ? eventArgs.Location : ClampToSelection(eventArgs.Location));
                    Invalidate(_lockedSelection);
                }
                else if (_annotations.IsDrawing)
                {
                    _annotations.Extend(ClampToSelection(eventArgs.Location));
                    Invalidate(_lockedSelection);
                }
                else if (_annotations.HasPendingCurve)
                {
                    _annotations.SetCurveBend(ClampToSelection(eventArgs.Location));
                    Invalidate(_lockedSelection);
                }
                else
                {
                    UpdateAnnotationCursor(eventArgs.Location);
                }
                return;
            }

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
            if (eventArgs.Button != MouseButtons.Left)
            {
                return;
            }

            if (!_lockedSelection.IsEmpty)
            {
                if (_draggingText)
                {
                    DragTextEditor(eventArgs.Location);
                    _draggingText = false;
                    Capture = false;
                    _textEditor.Focus();
                    UpdateAnnotationUi();
                }
                else if (_annotations.IsMoving)
                {
                    _annotations.EndMove(_annotations.IsRotating ? eventArgs.Location : ClampToSelection(eventArgs.Location));
                    Capture = false;
                    UpdateAnnotationUi();
                }
                else if (_annotations.IsDrawing)
                {
                    _annotations.End(ClampToSelection(eventArgs.Location));
                    Capture = false;
                    UpdateAnnotationUi();
                }
                return;
            }

            if (!_dragging)
            {
                return;
            }

            _dragCurrent = ClampToClient(eventArgs.Location);
            _dragging = false;

            if (_hasDragged)
            {
                Rectangle selection = GetSelectionRectangle();
                if (selection.Width > 1 && selection.Height > 1)
                {
                    LockSelection(selection, eventArgs.Location);
                    return;
                }

                Close();
                return;
            }

            WindowInfo clickedWindow = WindowTargetResolver.Find(
                ClientToScreen(eventArgs.Location),
                _windows);
            if (_mouseDownWindow != null && AreSameWindow(_mouseDownWindow, clickedWindow))
            {
                LockSelection(ScreenToClient(clickedWindow.Bounds), eventArgs.Location);
                return;
            }

            Close();
        }

        protected override void OnMouseCaptureChanged(EventArgs eventArgs)
        {
            base.OnMouseCaptureChanged(eventArgs);
            if (!Capture) { _draggingText = false; }
            if (!Capture && (_annotations.IsDrawing || _annotations.IsMoving))
            {
                _annotations.Cancel();
                UpdateAnnotationUi();
            }
        }

        protected override bool ProcessCmdKey(ref Message message, Keys keyData)
        {
            if (HasTextEditor && keyData != (Keys.Control | Keys.S))
            {
                if (keyData == (Keys.Control | Keys.Enter))
                {
                    CommitTextEditor();
                    return true;
                }
                if (keyData == Keys.Escape)
                {
                    CancelTextEditor();
                    return true;
                }
                return base.ProcessCmdKey(ref message, keyData);
            }
            if (!_lockedSelection.IsEmpty)
            {
                switch (keyData)
                {
                    case Keys.Control | Keys.S:
                        SaveScreenshot();
                        return true;
                    case Keys.Control | Keys.C:
                    case Keys.Enter:
                        CopyScreenshot();
                        return true;
                    case Keys.Delete:
                        if (_annotations.DeleteSelected())
                        {
                            UpdateAnnotationUi();
                            return true;
                        }
                        break;
                    case Keys.Control | Keys.Z:
                        UndoAnnotation();
                        return true;
                    case Keys.Escape:
                        CancelCurrentEdit();
                        return true;
                }
            }
            return base.ProcessCmdKey(ref message, keyData);
        }

        protected override void OnKeyDown(KeyEventArgs eventArgs)
        {
            base.OnKeyDown(eventArgs);
            if (eventArgs.KeyCode == Keys.Escape)
            {
                CancelCurrentEdit();
                eventArgs.SuppressKeyPress = true;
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
                CancelTextEditor();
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

        private void LockSelection(Rectangle selection, Point mousePosition)
        {
            _lockedSelection = Rectangle.Intersect(ClientRectangle, selection);
            if (_lockedSelection.Width <= 1 || _lockedSelection.Height <= 1)
            {
                Close();
                return;
            }
            _annotationToolbar = new AnnotationToolbar();
            _annotationToolbar.CanUndo = false;
            _annotationToolbar.ToolChanged += delegate
            {
                CommitTextEditor();
                _annotations.Cancel();
                UpdateAnnotationUi();
            };
            _annotationToolbar.UndoRequested += delegate { UndoAnnotation(); };
            _annotationToolbar.FontRequested += delegate { ChooseTextFont(); };
            _annotationToolbar.ColorChanged += delegate { ApplyTextColor(); };
            _annotationToolbar.StrokeWidthChanged += delegate
            {
                _annotations.SetSelectedWidth(_annotationToolbar.StrokeWidth);
                UpdateAnnotationUi();
            };
            _annotationToolbar.SaveRequested += delegate { SaveScreenshot(); };
            _annotationToolbar.CopyRequested += delegate { CopyScreenshot(); };
            _annotationToolbar.ExtractRequested += OnExtractRequested;
            _annotationToolbar.CancelRequested += delegate { Close(); };
            _annotationToolbar.RecordingRequested += audio => BeginInvoke((MethodInvoker)delegate { ChooseRecordingPath(audio); });
            Controls.Add(_annotationToolbar);

            Rectangle monitor = ScreenToClient(Screen.FromPoint(ClientToScreen(mousePosition)).Bounds);
            Rectangle onMonitor = Rectangle.Intersect(monitor, _lockedSelection);
            const int gap = 8;
            Size toolbarSize = _annotationToolbar.GetPreferredSize(Size.Empty);
            if (toolbarSize.Width > monitor.Width)
            {
                _annotationToolbar.AutoSize = false;
                _annotationToolbar.CanOverflow = true;
                toolbarSize.Width = monitor.Width;
            }
            _annotationToolbar.Size = toolbarSize;
            int left = Math.Max(monitor.Left, Math.Min(monitor.Right - toolbarSize.Width, onMonitor.Right - toolbarSize.Width));
            int top = onMonitor.Bottom + gap;
            if (top + toolbarSize.Height > monitor.Bottom)
            {
                top = onMonitor.Top - toolbarSize.Height - gap;
            }
            top = Math.Max(monitor.Top, top);
            _annotationToolbar.Location = new Point(left, top);
            _annotationToolbar.BringToFront();
            Invalidate();
            ShowRequestedRecordingMenu();
        }

        private Point ClampToSelection(Point point)
        {
            return new Point(
                Math.Max(_lockedSelection.Left, Math.Min(_lockedSelection.Right - 1, point.X)),
                Math.Max(_lockedSelection.Top, Math.Min(_lockedSelection.Bottom - 1, point.Y)));
        }

        private void UndoAnnotation()
        {
            bool preview = _annotations.IsMoving || _annotations.IsDrawing || _annotations.HasPendingCurve;
            CommitTextEditor();
            if (preview)
            {
                _annotations.Cancel();
            }
            else
            {
                _annotations.Undo();
            }
            UpdateAnnotationUi();
        }

        private void CancelCurrentEdit()
        {
            if (HasTextEditor)
            {
                CancelTextEditor();
            }
            else if (_annotations.IsMoving || _annotations.IsDrawing || _annotations.HasPendingCurve)
            {
                _annotations.Cancel();
                Capture = false;
                UpdateAnnotationUi();
            }
            else
            {
                Close();
            }
        }

        private static Cursor CreateRotationCursor()
        {
            const int size = 32;
            const int maskLength = size * 4;
            using (var bitmap = new Bitmap(size, size))
            using (Graphics graphics = Graphics.FromImage(bitmap))
            using (var stream = new MemoryStream())
            using (var writer = new BinaryWriter(stream))
            {
                graphics.SmoothingMode = SmoothingMode.AntiAlias;
                using (var outline = new Pen(Color.White, 5f))
                using (var fill = new Pen(Color.FromArgb(7, 91, 209), 2.5f))
                {
                    AnnotationLayer.DrawRotationGlyph(graphics, outline, PointF.Empty, 1);
                    AnnotationLayer.DrawRotationGlyph(graphics, fill, PointF.Empty, 1);
                }
                graphics.Flush();

                // CUR header and 32-bit DIB, followed by its transparency mask.
                writer.Write((short)0); writer.Write((short)2); writer.Write((short)1);
                writer.Write((byte)size); writer.Write((byte)size); writer.Write((short)0);
                writer.Write((short)16); writer.Write((short)16);
                writer.Write(40 + size * size * 4 + maskLength); writer.Write(22);
                writer.Write(40); writer.Write(size); writer.Write(size * 2);
                writer.Write((short)1); writer.Write((short)32);
                for (int field = 0; field < 6; field++) { writer.Write(0); }
                for (int y = size - 1; y >= 0; y--)
                {
                    for (int x = 0; x < size; x++) { writer.Write(bitmap.GetPixel(x, y).ToArgb()); }
                }
                for (int y = size - 1; y >= 0; y--)
                {
                    for (int start = 0; start < size; start += 8)
                    {
                        int mask = 0;
                        for (int bit = 0; bit < 8; bit++)
                        {
                            if (bitmap.GetPixel(start + bit, y).A == 0) { mask |= 128 >> bit; }
                        }
                        writer.Write((byte)mask);
                    }
                }
                writer.Flush();
                stream.Position = 0;
                try { return new Cursor(stream); }
                catch (ArgumentException) { return Cursors.Hand; }
            }
        }

        private void UpdateAnnotationCursor(Point point)
        {
            Point corner;
            if (HasTextEditor)
            {
                Cursor = TextEditorCursor(point, out corner) ?? Cursors.Default;
                return;
            }
            corner = _annotations.ResizeCornerAt(point, _lockedSelection);
            Cursor = !corner.IsEmpty ? ResizeCursor(corner)
                : _annotations.CanRotateAt(point, _lockedSelection) ? RotationCursor
                : _lockedSelection.Contains(point) && _annotations.CanMoveAt(point) ? Cursors.SizeAll
                : _annotationToolbar.SelectedTool == AnnotationTool.Text ? Cursors.IBeam : Cursors.Cross;
        }

        private void UpdateAnnotationUi()
        {
            UpdateAnnotationCursor(PointToClient(System.Windows.Forms.Cursor.Position));
            _annotationToolbar.CanUndo = _annotations.CanUndo || _annotations.HasPendingCurve;
            _annotationToolbar.CanFormatText = HasTextEditor || _annotations.HasSelectedText;
            Invalidate(_lockedSelection);

            string hint = null;
            if (_annotationToolbar.SelectedTool == AnnotationTool.Curve)
            {
                hint = _annotations.HasPendingCurve
                    ? UiText.Choose("移动鼠标调整弧度，单击确认", "Move to bend the curve, then click to confirm")
                    : UiText.Choose("拖动确定曲线的两个端点", "Drag to place the curve endpoints");
            }
            else if (_annotationToolbar.SelectedTool == AnnotationTool.Text)
            {
                hint = UiText.Choose("单击输入，点框外确认，双击重编", "Click to type, click outside to confirm, double-click to edit");
            }

            if (hint != _annotationHint)
            {
                InvalidateClientRectangle(_annotationHintBounds);
                _annotationHint = hint;
                if (hint == null)
                {
                    _annotationHintBounds = Rectangle.Empty;
                    return;
                }

                Rectangle monitor = ScreenToClient(Screen.FromPoint(ClientToScreen(_annotationToolbar.Location)).Bounds);
                const int height = 25;
                int width = Math.Min(MeasureLabelWidth(hint) + 18, monitor.Width);
                int left = Math.Max(monitor.Left, Math.Min(_lockedSelection.Left, monitor.Right - width));
                int top = _lockedSelection.Top - height - 6;
                if (top < monitor.Top || _annotationToolbar.Bounds.IntersectsWith(new Rectangle(left, top, width, height)))
                {
                    top = Math.Min(_lockedSelection.Top + 6, monitor.Bottom - height);
                }
                _annotationHintBounds = new Rectangle(left, top, width, height);
                InvalidateClientRectangle(_annotationHintBounds);
            }
        }

        internal static Bitmap RenderScreenshot(Bitmap screen, Rectangle selection, AnnotationLayer annotations)
        {
            Bitmap image = screen.Clone(selection, screen.PixelFormat);
            try
            {
                using (Graphics graphics = Graphics.FromImage(image))
                {
                    graphics.TranslateTransform(-selection.Left, -selection.Top);
                    annotations.Draw(graphics);
                }
                return image;
            }
            catch
            {
                image.Dispose();
                throw;
            }
        }

        private void CopyScreenshot()
        {
            CommitTextEditor();
            _annotations.Cancel();
            UpdateAnnotationUi();
            try
            {
                using (Bitmap image = RenderScreenshot(_screenBitmap, _lockedSelection, _annotations))
                {
                    SetClipboardImageWithRetry(image);
                }
                Close();
            }
            catch (ExternalException)
            {
                MessageBox.Show(this, UiText.Choose("剪贴板暂时不可用，请再试一次。", "The clipboard is busy. Try again."),
                    Text, MessageBoxButtons.OK, MessageBoxIcon.Warning);
            }
        }

        private void SaveScreenshot()
        {
            CommitTextEditor();
            _annotations.Cancel();
            UpdateAnnotationUi();
            using (SaveFileDialog dialog = new SaveFileDialog())
            {
                dialog.Title = UiText.Choose("保存截图", "Save screenshot");
                dialog.Filter = UiText.Choose("PNG 图像 (*.png)|*.png", "PNG image (*.png)|*.png");
                dialog.DefaultExt = "png";
                dialog.AddExtension = true;
                dialog.RestoreDirectory = true;
                ApplyPreferredSaveFolder(dialog);
                dialog.FileName = DateTime.Now.ToString(UiText.Choose("'截图_'yyyyMMdd_HHmmss'.png'", "'Screenshot_'yyyyMMdd_HHmmss'.png'"));
                if (dialog.ShowDialog(this) != DialogResult.OK)
                {
                    return;
                }

                try
                {
                    using (Bitmap image = RenderScreenshot(_screenBitmap, _lockedSelection, _annotations))
                    {
                        image.Save(dialog.FileName, ImageFormat.Png);
                    }
                    Close();
                }
                catch (Exception error)
                {
                    if (!(error is ExternalException || error is IOException || error is UnauthorizedAccessException))
                    {
                        throw;
                    }
                    MessageBox.Show(this,
                        UiText.Choose("保存失败，请选择其他文件夹后重试。", "Could not save the screenshot. Choose another folder and try again."),
                        Text, MessageBoxButtons.OK, MessageBoxIcon.Warning);
                }
            }
        }

        private void ChooseRecordingPath(RecordingAudio audio)
        {
            Action<Rectangle, string, RecordingAudio> handler = RecordingRequested;
            if (handler == null || IsDisposed)
            {
                return;
            }

            Rectangle region = new Rectangle(ClientToScreen(_lockedSelection.Location), _lockedSelection.Size);
            if (region.Width < 16 || region.Height < 16 || !Screen.FromRectangle(region).Bounds.Contains(region))
            {
                MessageBox.Show(this,
                    UiText.Choose("录屏区域至少为 16 × 16 像素，并且须位于同一台显示器内。请按 Esc 后重新框选。",
                        "Select a recording area of at least 16 × 16 pixels on one display. Press Esc to select a new area."),
                    Text, MessageBoxButtons.OK, MessageBoxIcon.Warning);
                return;
            }

            string path;
            using (SaveFileDialog dialog = new SaveFileDialog())
            {
                dialog.Title = UiText.Choose("保存录屏", "Save recording");
                dialog.Filter = UiText.Choose("MP4 视频 (*.mp4)|*.mp4", "MP4 video (*.mp4)|*.mp4");
                dialog.DefaultExt = "mp4";
                dialog.AddExtension = true;
                dialog.RestoreDirectory = true;
                ApplyPreferredSaveFolder(dialog);
                dialog.FileName = DateTime.Now.ToString(UiText.Choose("'录屏_'yyyyMMdd_HHmmss'.mp4'", "'Recording_'yyyyMMdd_HHmmss'.mp4'"));
                if (dialog.ShowDialog(this) != DialogResult.OK)
                {
                    return;
                }
                path = dialog.FileName;
            }

            if (!string.Equals(Path.GetExtension(path), ".mp4", StringComparison.OrdinalIgnoreCase))
            {
                MessageBox.Show(this, UiText.Choose("录屏文件需要使用 .mp4 扩展名。", "Use the .mp4 file extension for recordings."),
                    Text, MessageBoxButtons.OK, MessageBoxIcon.Warning);
                return;
            }
            handler(region, path, audio);
        }

        private void ApplyPreferredSaveFolder(SaveFileDialog dialog)
        {
            if (Directory.Exists(SaveDirectory))
            {
                dialog.InitialDirectory = SaveDirectory;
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
            graphics.DrawString(UiText.AppName, _titleFont, _hintTextBrush, titleLeft, _hintBounds.Top + 13);
            int separatorLeft = titleLeft + (int)Math.Ceiling(graphics.MeasureString(UiText.AppName, _titleFont).Width) + 10;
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
