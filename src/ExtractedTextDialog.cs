using System;
using System.Drawing;
using System.Runtime.InteropServices;
using System.Windows.Forms;

namespace MiniSnip
{
    internal sealed class ExtractedTextDialog : Form
    {
        private readonly TextBox _result;
        private readonly Button _copy;
        private readonly Label _status;

        internal ExtractedTextDialog(string text)
        {
            Text = UiText.Choose("提取文字", "Extracted text");
            Font = SystemFonts.MessageBoxFont;
            AutoScaleMode = AutoScaleMode.Dpi;
            ClientSize = new Size(580, 360);
            MinimumSize = new Size(365, 230);
            StartPosition = FormStartPosition.CenterParent;
            MinimizeBox = false;
            MaximizeBox = false;
            ShowInTaskbar = false;
            ShowIcon = false;
            TopMost = true;

            _result = new TextBox
            {
                AccessibleName = UiText.Choose("提取的文字", "Extracted text"),
                Dock = DockStyle.Fill,
                Margin = Padding.Empty,
                Multiline = true,
                AcceptsReturn = true,
                ScrollBars = ScrollBars.Vertical,
                WordWrap = true,
                Text = (text ?? string.Empty).Replace("\r\n", "\n").Replace('\r', '\n').Replace("\n", Environment.NewLine)
            };
            _result.TextChanged += delegate
            {
                _copy.Enabled = _result.TextLength != 0;
                _status.Text = string.Empty;
            };

            _status = new Label
            {
                Dock = DockStyle.Fill,
                TextAlign = ContentAlignment.MiddleLeft
            };
            _copy = new Button
            {
                AutoSize = true,
                Text = UiText.Choose("复制全部", "Copy all"),
                Enabled = _result.TextLength != 0
            };
            _copy.Click += CopyAll;

            Button close = new Button
            {
                AutoSize = true,
                DialogResult = DialogResult.Cancel,
                Text = UiText.Choose("关闭", "Close")
            };

            TableLayoutPanel actions = new TableLayoutPanel
            {
                Dock = DockStyle.Fill,
                AutoSize = true,
                ColumnCount = 3,
                RowCount = 1,
                Margin = new Padding(0, 8, 0, 0)
            };
            actions.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100f));
            actions.ColumnStyles.Add(new ColumnStyle(SizeType.AutoSize));
            actions.ColumnStyles.Add(new ColumnStyle(SizeType.AutoSize));
            actions.Controls.Add(_status, 0, 0);
            actions.Controls.Add(_copy, 1, 0);
            actions.Controls.Add(close, 2, 0);

            TableLayoutPanel body = new TableLayoutPanel
            {
                Dock = DockStyle.Fill,
                Padding = new Padding(12),
                ColumnCount = 1,
                RowCount = 2
            };
            body.RowStyles.Add(new RowStyle(SizeType.Percent, 100f));
            body.RowStyles.Add(new RowStyle(SizeType.AutoSize));
            body.Controls.Add(_result, 0, 0);
            body.Controls.Add(actions, 0, 1);
            Controls.Add(body);

            CancelButton = close;
            ActiveControl = _result;
        }

        protected override bool ProcessCmdKey(ref Message message, Keys keyData)
        {
            if (_result.Focused && keyData == (Keys.Control | Keys.A))
            {
                _result.SelectAll();
                return true;
            }
            return base.ProcessCmdKey(ref message, keyData);
        }

        private void CopyAll(object sender, EventArgs eventArgs)
        {
            if (_result.TextLength == 0)
            {
                return;
            }

            var data = new DataObject();
            data.SetText(_result.Text, TextDataFormat.UnicodeText);
            try
            {
                Clipboard.SetDataObject(data, true, 5, 60);
                _status.ForeColor = SystemColors.ControlText;
                _status.Text = UiText.Choose("已复制全部文字", "All text copied");
            }
            catch (ExternalException)
            {
                _status.ForeColor = Color.Firebrick;
                _status.Text = UiText.Choose("剪贴板正忙，请重试。", "Clipboard is busy. Try again.");
            }
        }
    }
}
