using System;
using System.Drawing;
using System.Windows.Forms;

namespace MiniSnip
{
    internal sealed partial class CaptureOverlayForm
    {
        private TextBox _textEditor;
        private Font _textEditorFont;
        private Rectangle _textBounds;
        private Rectangle _textDragBounds;
        private Point _textDragOrigin;
        private Point _textDragCorner;
        private bool _draggingText;
        private bool _autoGrowText;

        private bool HasTextEditor { get { return _textEditor != null; } }

        private void OpenTextEditor(Point location)
        {
            Font font = AnnotationLayer.CreateTextFont();
            int width = Math.Min(200, _lockedSelection.Width - 2);
            int height = Math.Min(font.Height + 16, _lockedSelection.Height - 2);
            if (width < 16 || height < 16)
            {
                font.Dispose();
                return;
            }
            int x = Math.Min(location.X, _lockedSelection.Right - width - 1);
            int y = Math.Min(location.Y, _lockedSelection.Bottom - height - 1);
            BeginTextEditor(new Rectangle(x, y, width, height), "", _annotationToolbar.SelectedColor, font, true);
        }

        private bool ReopenTextEditor(Point location)
        {
            Rectangle bounds;
            string value;
            Color color;
            Font font;
            if (!_annotations.TryEditText(location, out bounds, out value, out color, out font)) { return false; }
            BeginTextEditor(bounds, value, color, font, false);
            return true;
        }

        private void BeginTextEditor(Rectangle bounds, string value, Color color, Font font, bool autoGrow)
        {
            _textEditorFont = font;
            _autoGrowText = autoGrow;
            _textEditor = new TextBox
            {
                AccessibleName = UiText.Choose("截图标注文本", "Screenshot annotation text"),
                Multiline = true,
                AcceptsReturn = true,
                WordWrap = true,
                AutoSize = false,
                BorderStyle = BorderStyle.None,
                Font = font,
                Text = value,
                ForeColor = color,
                BackColor = TextEditorBackground(color),
                Cursor = Cursors.IBeam
            };
            LayoutTextEditor(bounds);
            _textEditor.TextChanged += delegate { GrowTextEditor(_textEditorFont.Height + 16); };
            _textEditor.KeyDown += OnTextEditorKeyDown;
            Controls.Add(_textEditor);
            _textEditor.BringToFront();
            _annotationToolbar.BringToFront();
            _textEditor.Focus();
            _textEditor.SelectionStart = _textEditor.TextLength;
            UpdateAnnotationUi();
        }

        private void LayoutTextEditor(Rectangle bounds)
        {
            _textBounds = bounds;
            int inset = AnnotationLayer.TextInset(bounds.Width, bounds.Height);
            bounds.Inflate(-inset, -inset);
            _textEditor.Bounds = bounds;
            Invalidate(_lockedSelection);
        }

        private void DrawTextEditorFrame(Graphics graphics)
        {
            using (var pen = new Pen(Color.FromArgb(17, 114, 165), 1.5f))
            {
                graphics.DrawRectangle(pen, _textBounds);
                foreach (Point corner in AnnotationLayer.TextCorners)
                {
                    AnnotationLayer.DrawTextGrip(graphics, pen, AnnotationLayer.TextCorner(_textBounds, corner));
                }
            }
        }

        private Cursor TextEditorCursor(Point point, out Point corner)
        {
            foreach (Point candidate in AnnotationLayer.TextCorners)
            {
                if (AnnotationLayer.IsNearHandle(point, AnnotationLayer.TextCorner(_textBounds, candidate)))
                {
                    corner = candidate;
                    return ResizeCursor(corner);
                }
            }
            corner = Point.Empty;
            Rectangle border = _textBounds;
            border.Inflate(3, 3);
            return border.Contains(point) && !_textEditor.Bounds.Contains(point) ? Cursors.SizeAll : null;
        }

        private static Cursor ResizeCursor(Point corner)
        {
            return corner.X == corner.Y ? Cursors.SizeNWSE : Cursors.SizeNESW;
        }

        private bool TryBeginTextDrag(Point point)
        {
            Cursor cursor = TextEditorCursor(point, out _textDragCorner);
            if (cursor == null) { return false; }
            _textDragOrigin = point;
            _textDragBounds = _textBounds;
            _draggingText = true;
            Cursor = cursor;
            Capture = true;
            return true;
        }

        private void DragTextEditor(Point point)
        {
            int dx = point.X - _textDragOrigin.X;
            int dy = point.Y - _textDragOrigin.Y;
            Rectangle bounds = _textDragBounds;
            if (_textDragCorner.IsEmpty)
            {
                bounds.X = Math.Max(_lockedSelection.Left, Math.Min(_lockedSelection.Right - bounds.Width - 1, bounds.X + dx));
                bounds.Y = Math.Max(_lockedSelection.Top, Math.Min(_lockedSelection.Bottom - bounds.Height - 1, bounds.Y + dy));
            }
            else
            {
                int left = bounds.Left;
                int right = bounds.Right;
                int top = bounds.Top;
                int bottom = bounds.Bottom;
                int minWidth = Math.Min(20, bounds.Width);
                int minHeight = Math.Min(16, bounds.Height);
                if (_textDragCorner.X < 0) { left = Math.Min(right - minWidth, Math.Max(_lockedSelection.Left, left + dx)); }
                else { right = Math.Max(left + minWidth, Math.Min(_lockedSelection.Right - 1, right + dx)); }
                if (_textDragCorner.Y < 0) { top = Math.Min(bottom - minHeight, Math.Max(_lockedSelection.Top, top + dy)); }
                else { bottom = Math.Max(top + minHeight, Math.Min(_lockedSelection.Bottom - 1, bottom + dy)); }
                bounds = Rectangle.FromLTRB(left, top, right, bottom);
                if (bounds != _textDragBounds) { _autoGrowText = false; }
            }
            LayoutTextEditor(bounds);
        }

        private static Color TextEditorBackground(Color color)
        {
            return color.R * 299 + color.G * 587 + color.B * 114 > 145000
                ? Color.FromArgb(29, 40, 53) : SystemColors.Window;
        }

        private void ApplyTextColor()
        {
            Color color = _annotationToolbar.SelectedColor;
            if (HasTextEditor)
            {
                _textEditor.ForeColor = color;
                _textEditor.BackColor = TextEditorBackground(color);
                _textEditor.Focus();
            }
            else
            {
                _annotations.SetSelectedTextColor(color);
            }
            UpdateAnnotationUi();
        }

        private void ChooseTextFont()
        {
            if (!HasTextEditor && !_annotations.HasSelectedText) { return; }
            using (Font current = HasTextEditor ? (Font)_textEditorFont.Clone() : _annotations.SelectedTextFont())
            using (var dialog = new FontDialog { Font = current, FontMustExist = true, MinSize = 6, MaxSize = 144 })
            {
                if (dialog.ShowDialog(this) != DialogResult.OK)
                {
                    if (HasTextEditor) { _textEditor.Focus(); }
                    return;
                }
                using (Font font = dialog.Font)
                {
                    if (HasTextEditor)
                    {
                        Font previous = _textEditorFont;
                        _textEditorFont = (Font)font.Clone();
                        _textEditor.Font = _textEditorFont;
                        previous.Dispose();
                        GrowTextEditor(_textEditorFont.Height + 6);
                        _textEditor.Focus();
                    }
                    else
                    {
                        _annotations.SetSelectedTextFont(font);
                    }
                }
            }
            UpdateAnnotationUi();
        }

        private void OnTextEditorKeyDown(object sender, KeyEventArgs eventArgs)
        {
            switch (eventArgs.KeyData)
            {
                case Keys.Control | Keys.Enter:
                    eventArgs.SuppressKeyPress = true;
                    CommitTextEditor();
                    break;
                case Keys.Escape:
                    eventArgs.SuppressKeyPress = true;
                    CancelTextEditor();
                    break;
            }
        }

        private void GrowTextEditor(int initialHeight)
        {
            TextBox editor = _textEditor;
            if (editor == null || !_autoGrowText) { return; }

            Size measureWithin = new Size(Math.Max(1, editor.ClientSize.Width - 4), int.MaxValue);
            Size textSize = TextRenderer.MeasureText(editor.Text + " ", editor.Font, measureWithin,
                TextFormatFlags.WordBreak | TextFormatFlags.TextBoxControl | TextFormatFlags.NoPrefix);
            Rectangle bounds = _textBounds;
            bounds.Height = Math.Min(_lockedSelection.Bottom - bounds.Top - 1, Math.Max(initialHeight, textSize.Height + 12));
            LayoutTextEditor(bounds);
        }

        private void CommitTextEditor()
        {
            TextBox editor = _textEditor;
            if (editor == null)
            {
                return;
            }

            _annotations.CommitTextEdit(editor.ForeColor, _textBounds, editor.Text, _textEditorFont);
            CancelTextEditor();
            _annotationToolbar.CanUndo = _annotations.CanUndo;
        }

        private void CancelTextEditor()
        {
            TextBox editor = _textEditor;
            if (editor == null)
            {
                return;
            }

            _textEditor = null;
            _annotations.CancelTextEdit();
            if (_draggingText)
            {
                _draggingText = false;
                Capture = false;
            }
            editor.Dispose();
            _textEditorFont.Dispose();
            _textEditorFont = null;
            _annotationToolbar.CanFormatText = _annotations.HasSelectedText;
            Invalidate(_lockedSelection);
        }
    }
}
