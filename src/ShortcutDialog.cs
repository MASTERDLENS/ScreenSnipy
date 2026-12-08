using System;
using System.Drawing;
using System.Windows.Forms;

namespace MiniSnip
{
    internal sealed class ShortcutDialog : Form
    {
        private readonly ShortcutInput _input;
        private readonly Label _message;
        private readonly Button _save;

        internal HotkeyShortcut SelectedShortcut { get; private set; }

        internal ShortcutDialog(string title, HotkeyShortcut current)
        {
            SelectedShortcut = current;
            Text = title;
            Font = SystemFonts.MessageBoxFont;
            AutoScaleMode = AutoScaleMode.Dpi;
            AutoSize = true;
            AutoSizeMode = AutoSizeMode.GrowAndShrink;
            FormBorderStyle = FormBorderStyle.FixedDialog;
            MaximizeBox = false;
            MinimizeBox = false;
            ShowInTaskbar = false;
            StartPosition = FormStartPosition.CenterScreen;
            TopMost = true;

            Label label = new Label
            {
                AutoSize = true,
                Text = UiText.Choose("按下新的组合键。", "Press the new key combination.")
            };
            _input = new ShortcutInput
            {
                AccessibleName = UiText.Choose("快捷键", "Shortcut"),
                Dock = DockStyle.Fill,
                ReadOnly = true,
                BackColor = SystemColors.Window,
                Text = SelectedShortcut.ToString()
            };
            _input.ShortcutEntered += PreviewShortcut;

            _message = new Label
            {
                AutoSize = true,
                MaximumSize = new Size(330, 0),
                Margin = new Padding(3, 4, 3, 4),
                ForeColor = Color.Firebrick
            };

            _save = new Button
            {
                AutoSize = true,
                Text = UiText.Choose("保存", "Save"),
                DialogResult = DialogResult.OK
            };
            Button cancel = new Button
            {
                AutoSize = true,
                Text = UiText.Choose("取消", "Cancel"),
                DialogResult = DialogResult.Cancel
            };

            FlowLayoutPanel actions = new FlowLayoutPanel
            {
                AutoSize = true,
                AutoSizeMode = AutoSizeMode.GrowAndShrink,
                Dock = DockStyle.Fill,
                FlowDirection = FlowDirection.RightToLeft,
                WrapContents = false
            };
            actions.Controls.Add(cancel);
            actions.Controls.Add(_save);

            TableLayoutPanel body = new TableLayoutPanel
            {
                AutoSize = true,
                AutoSizeMode = AutoSizeMode.GrowAndShrink,
                ColumnCount = 1,
                RowCount = 4,
                Padding = new Padding(12),
                MinimumSize = new Size(355, 0),
                Dock = DockStyle.Fill
            };
            body.Controls.Add(label, 0, 0);
            body.Controls.Add(_input, 0, 1);
            body.Controls.Add(_message, 0, 2);
            body.Controls.Add(actions, 0, 3);
            Controls.Add(body);

            AcceptButton = _save;
            CancelButton = cancel;
            ActiveControl = _input;
        }

        private void PreviewShortcut(Keys keyData)
        {
            HotkeyShortcut shortcut;
            bool valid = HotkeyShortcut.TryCreate(keyData, out shortcut);
            _save.Enabled = valid;
            if (valid)
            {
                SelectedShortcut = shortcut;
                _input.Text = shortcut.ToString();
                _message.Text = string.Empty;
            }
            else
            {
                _message.Text = UiText.Choose(
                    "请使用 Ctrl、Alt 或 Shift 加一个主键。",
                    "Use Ctrl, Alt or Shift with another key.");
            }
        }

        private sealed class ShortcutInput : TextBox
        {
            internal event Action<Keys> ShortcutEntered;

            protected override bool ProcessCmdKey(ref Message message, Keys keyData)
            {
                Keys key = keyData & Keys.KeyCode;
                if (key == Keys.Tab || keyData == Keys.Escape || keyData == Keys.Enter)
                {
                    return base.ProcessCmdKey(ref message, keyData);
                }
                // Wait for the main key while the user is still holding down modifiers.
                if (key != Keys.ControlKey && key != Keys.ShiftKey && key != Keys.Menu)
                {
                    Action<Keys> handler = ShortcutEntered;
                    if (handler != null)
                    {
                        handler(keyData);
                    }
                }
                return true;
            }
        }
    }
}
