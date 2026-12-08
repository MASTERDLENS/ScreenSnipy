using System;
using System.Drawing;
using System.Windows.Forms;

namespace MiniSnip
{
    internal sealed partial class CaptureOverlayForm
    {
        private TextBox _textEditor;
        private Font _textEditorFont;

        private bool HasTextEditor
        {
            get { return _textEditor != null; }
        }

        private void OpenTextEditor(Point location)
        {
            if (!_lockedSelection.Contains(location))
            {
                return;
            }

            CommitTextEditor();

            Color color = _annotationToolbar.SelectedColor;
            _textEditorFont = AnnotationLayer.CreateTextFont();
            _textEditor = new TextBox
            {
                AccessibleName = UiText.Choose("截图标注文本", "Screenshot annotation text"),
                Multiline = true,
                AcceptsReturn = true,
                WordWrap = true,
                AutoSize = false,
                BorderStyle = BorderStyle.FixedSingle,
                Font = _textEditorFont,
                ForeColor = color,
                BackColor = color.R * 299 + color.G * 587 + color.B * 114 > 145000
                    ? Color.FromArgb(29, 40, 53) : SystemColors.Window,
                Cursor = Cursors.IBeam
            };

            int minWidth = Math.Min(120, _lockedSelection.Width);
            int lineHeight = _textEditorFont.Height + 6;
            int x = Math.Min(location.X, _lockedSelection.Right - minWidth);
            int y = Math.Min(location.Y, _lockedSelection.Bottom - Math.Min(lineHeight, _lockedSelection.Height));
            int width = Math.Min(320, _lockedSelection.Right - x);
            int height = Math.Min(lineHeight * 3, _lockedSelection.Bottom - y);
            _textEditor.Bounds = new Rectangle(x, y, width, height);
            _textEditor.TextChanged += delegate { GrowTextEditor(height); };
            _textEditor.KeyDown += OnTextEditorKeyDown;

            Controls.Add(_textEditor);
            _textEditor.BringToFront();
            _annotationToolbar.BringToFront();
            _textEditor.Focus();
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
            if (editor == null)
            {
                return;
            }

            Size measureWithin = new Size(Math.Max(1, editor.ClientSize.Width - 4), int.MaxValue);
            Size textSize = TextRenderer.MeasureText(editor.Text + " ", editor.Font, measureWithin,
                TextFormatFlags.WordBreak | TextFormatFlags.TextBoxControl | TextFormatFlags.NoPrefix);
            editor.Height = Math.Min(_lockedSelection.Bottom - editor.Top, Math.Max(initialHeight, textSize.Height + 6));
        }

        private void CommitTextEditor()
        {
            TextBox editor = _textEditor;
            if (editor == null)
            {
                return;
            }

            Rectangle bounds = editor.Bounds;
            if (bounds.Width > 4 && bounds.Height > 4)
            {
                bounds.Inflate(-2, -2);
            }
            _annotations.AddText(editor.ForeColor, bounds, editor.Text);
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
            Rectangle bounds = editor.Bounds;
            editor.Dispose();
            _textEditorFont.Dispose();
            _textEditorFont = null;
            Invalidate(bounds);
        }
    }
}
