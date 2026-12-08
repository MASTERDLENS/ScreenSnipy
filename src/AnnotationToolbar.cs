using System;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Windows.Forms;

namespace MiniSnip
{
    internal sealed class AnnotationToolbar : ToolStrip
    {
        private static readonly Color Background = Color.FromArgb(25, 37, 50);
        private static readonly Color Foreground = Color.FromArgb(243, 248, 252);
        private static readonly Color Border = Color.FromArgb(74, 99, 121);
        private static readonly Color Highlight = Color.FromArgb(52, 77, 99);
        private static readonly Color Red = Color.FromArgb(232, 43, 57);

        private readonly ToolStripButton[] _toolButtons;
        private readonly ToolStripDropDownButton _lineMenu;
        private readonly ToolStripDropDownButton _recordMenu;
        private readonly ToolStripButton[] _colorButtons;
        private readonly ToolStripButton _undoButton;
        private readonly ToolStripButton _extractButton;
        private readonly Bitmap[] _icons;

        internal event EventHandler ToolChanged;
        internal event EventHandler UndoRequested;
        internal event EventHandler StrokeWidthChanged;
        internal event EventHandler ColorChanged;
        internal event EventHandler FontRequested;
        private readonly ToolStripButton _fontButton;

        internal bool CanFormatText
        {
            set { _fontButton.Enabled = value; }
        }
        internal float StrokeWidth { get; private set; }
        internal event EventHandler SaveRequested;
        internal event EventHandler CopyRequested;
        internal event EventHandler ExtractRequested;
        internal event EventHandler CancelRequested;
        internal event Action<RecordingAudio> RecordingRequested;

        internal AnnotationTool SelectedTool { get; private set; }
        internal Color SelectedColor { get; private set; }

        internal bool CanUndo
        {
            set { _undoButton.Enabled = value; }
        }

        internal bool CanExtract
        {
            get { return _extractButton.Enabled; }
            set { _extractButton.Enabled = value; }
        }

        internal AnnotationToolbar()
        {
            AccessibleName = UiText.Choose("截图和录屏工具栏", "Screenshot and recording toolbar");
            Dock = DockStyle.None;
            GripStyle = ToolStripGripStyle.Hidden;
            CanOverflow = false;
            LayoutStyle = ToolStripLayoutStyle.HorizontalStackWithOverflow;
            AutoSize = true;
            TabStop = true;
            Padding = new Padding(5, 3, 5, 3);
            BackColor = Background;
            ForeColor = Foreground;
            Font = SystemFonts.MessageBoxFont;
            Renderer = new ToolStripProfessionalRenderer(new ToolbarColors());

            _toolButtons = new[]
            {
                CreateButton(UiText.Choose("矩形", "Rectangle"), UiText.Choose("绘制矩形", "Draw a rectangle")),
                CreateButton(UiText.Choose("椭圆", "Ellipse"), UiText.Choose("绘制圆形或椭圆", "Draw a circle or ellipse")),
                CreateButton(UiText.Choose("画笔", "Pen"), UiText.Choose("用鼠标自由标记", "Draw freehand")),
                CreateButton(UiText.Choose("文本", "Text"), UiText.Choose("单击选区添加文本", "Click in the selection to add text"))
            };
            AnnotationTool[] tools = { AnnotationTool.Rectangle, AnnotationTool.Ellipse, AnnotationTool.Pen, AnnotationTool.Text };
            for (int i = 0; i < _toolButtons.Length; i++)
            {
                ToolStripButton button = _toolButtons[i];
                AnnotationTool tool = tools[i];
                button.Click += delegate { SelectTool(button, tool); };
                Items.Add(button);
            }
            string lineLabel = UiText.Choose("线条", "Lines");
            _lineMenu = new ToolStripDropDownButton(lineLabel)
            {
                AccessibleName = lineLabel,
                ForeColor = Foreground,
                AutoToolTip = false,
                ToolTipText = UiText.Choose("选择箭头、直线或曲线", "Choose an arrow, straight line or curve")
            };
            _lineMenu.DropDownItems.Add(LineChoice(UiText.Choose("箭头", "Arrow"), AnnotationTool.Arrow));
            _lineMenu.DropDownItems.Add(LineChoice(UiText.Choose("直线", "Straight line"), AnnotationTool.Line));
            _lineMenu.DropDownItems.Add(LineChoice(UiText.Choose("曲线", "Curve"), AnnotationTool.Curve));
            Items.Insert(_toolButtons.Length - 1, _lineMenu);
            SelectTool(_toolButtons[0], AnnotationTool.Rectangle);
            StrokeWidth = 3;
            Items.Add(CreateWidthMenu());
            _fontButton = CreateButton(UiText.Choose("字体", "Font"),
                UiText.Choose("调整文本的字体、样式和字号", "Change text font, style and size"));
            _fontButton.Enabled = false;
            _fontButton.Click += delegate { Raise(FontRequested); };
            Items.Add(_fontButton);
            Items.Add(new ToolStripSeparator());

            Color[] colors = { Color.Black, Red, Color.FromArgb(16, 151, 71), Color.FromArgb(31, 105, 234), Color.FromArgb(247, 202, 29) };
            string[] names =
            {
                UiText.Choose("黑色", "Black"), UiText.Choose("红色", "Red"), UiText.Choose("绿色", "Green"),
                UiText.Choose("蓝色", "Blue"), UiText.Choose("黄色", "Yellow")
            };
            _icons = new Bitmap[colors.Length + 1];
            _colorButtons = new ToolStripButton[colors.Length];
            for (int i = 0; i < colors.Length; i++)
            {
                Color color = colors[i];
                ToolStripButton button = CreateButton(names[i], names[i]);
                _icons[i] = CreateSwatch(color);
                button.Image = _icons[i];
                button.DisplayStyle = ToolStripItemDisplayStyle.Image;
                button.Click += delegate { SelectColor(button, color); };
                _colorButtons[i] = button;
                Items.Add(button);
            }
            SelectColor(_colorButtons[1], Red);
            Items.Add(new ToolStripSeparator());

            _undoButton = CreateButton(UiText.Choose("撤销", "Undo"),
                UiText.Choose("撤销最后一笔 (Ctrl+Z)", "Undo last annotation (Ctrl+Z)"));
            _undoButton.Enabled = false;
            _undoButton.Click += delegate { Raise(UndoRequested); };
            Items.Add(_undoButton);

            ToolStripButton copyButton = CreateButton(UiText.Choose("复制", "Copy"),
                UiText.Choose("复制截图 (Ctrl+C)", "Copy screenshot (Ctrl+C)"));
            copyButton.Click += delegate { Raise(CopyRequested); };
            Items.Add(copyButton);

            _extractButton = CreateButton(UiText.Choose("提取文字", "Extract"),
                UiText.Choose("识别选区中的文字 (OCR)", "Extract text from the selection (OCR)"));
            _extractButton.Click += delegate { Raise(ExtractRequested); };
            Items.Add(_extractButton);

            ToolStripButton saveButton = CreateButton(UiText.Choose("保存", "Save"),
                UiText.Choose("选择文件夹并保存 PNG (Ctrl+S)", "Save screenshot as PNG (Ctrl+S)"));
            _icons[colors.Length] = CreateSaveIcon();
            saveButton.Image = _icons[colors.Length];
            saveButton.DisplayStyle = ToolStripItemDisplayStyle.ImageAndText;
            saveButton.Click += delegate { Raise(SaveRequested); };
            Items.Add(saveButton);

            Items.Add(new ToolStripSeparator());
            string recordLabel = UiText.Choose("录屏", "Record");
            _recordMenu = new ToolStripDropDownButton(recordLabel)
            {
                AccessibleName = recordLabel,
                ForeColor = Foreground,
                AutoToolTip = false,
                ToolTipText = UiText.Choose("选择音频选项并录制 MP4", "Choose audio options and record MP4")
            };
            _recordMenu.DropDownItems.Add(RecordingChoice(UiText.Choose("电脑声音", "System audio"), RecordingAudio.System));
            _recordMenu.DropDownItems.Add(RecordingChoice(UiText.Choose("麦克风", "Microphone"), RecordingAudio.Microphone));
            _recordMenu.DropDownItems.Add(RecordingChoice(UiText.Choose("电脑声音和麦克风", "System audio and microphone"),
                RecordingAudio.SystemAndMicrophone));
            _recordMenu.DropDownItems.Add(RecordingChoice(UiText.Choose("无音频", "None (video only)"), RecordingAudio.None));
            Items.Add(_recordMenu);

            ToolStripButton cancelButton = CreateButton(UiText.Choose("取消", "Cancel"), UiText.Choose("关闭截图 (Esc)", "Cancel capture (Esc)"));
            cancelButton.Click += delegate { Raise(CancelRequested); };
            Items.Add(cancelButton);
        }

        internal void ShowRecordingMenu()
        {
            if (_recordMenu.Placement == ToolStripItemPlacement.Overflow)
            {
                _recordMenu.DropDown.Show(this, new Point(0, Height));
            }
            else
            {
                _recordMenu.ShowDropDown();
            }
        }

        internal void HideRecordingMenu()
        {
            _recordMenu.HideDropDown();
        }

        protected override void Dispose(bool disposing)
        {
            base.Dispose(disposing);
            if (disposing && _icons != null)
            {
                foreach (Bitmap image in _icons)
                {
                    if (image != null)
                    {
                        image.Dispose();
                    }
                }
            }
        }

        private ToolStripMenuItem LineChoice(string label, AnnotationTool tool)
        {
            ToolStripMenuItem item = new ToolStripMenuItem(label) { Tag = tool };
            item.Click += delegate { SelectTool(null, tool); };
            return item;
        }

        private ToolStripMenuItem RecordingChoice(string label, RecordingAudio audio)
        {
            ToolStripMenuItem item = new ToolStripMenuItem(label);
            item.Click += delegate
            {
                Action<RecordingAudio> handler = RecordingRequested;
                if (handler != null)
                {
                    handler(audio);
                }
            };
            return item;
        }

        private ToolStripDropDownButton CreateWidthMenu()
        {
            string label = UiText.Choose("粗细", "Width");
            var menu = new ToolStripDropDownButton(label)
            {
                AccessibleName = label,
                AutoToolTip = false,
                ForeColor = Foreground,
                ToolTipText = UiText.Choose("调整标注线宽", "Change annotation stroke width")
            };
            foreach (int width in new[] { 1, 3, 6 })
            {
                int preset = width;
                menu.DropDownItems.Add(width + " px", null, delegate { SetStrokeWidth(preset); });
            }
            menu.DropDownItems.Add(new ToolStripSeparator());
            var input = new NumericUpDown { Minimum = 1, Maximum = 30, Value = 3, Width = 80,
                AccessibleName = UiText.Choose("自定义粗细（像素）", "Custom width in pixels") };
            menu.DropDownItems.Add(new ToolStripLabel(UiText.Choose("自定义（px）", "Custom (px)")));
            menu.DropDownItems.Add(new ToolStripControlHost(input));
            var apply = new ToolStripMenuItem(UiText.Choose("应用", "Apply"));
            apply.Click += delegate { SetStrokeWidth(input.Value); };
            input.KeyDown += delegate(object sender, KeyEventArgs args)
            {
                if (args.KeyCode == Keys.Enter)
                {
                    args.SuppressKeyPress = true;
                    SetStrokeWidth(input.Value);
                    menu.HideDropDown();
                }
            };
            menu.DropDownItems.Add(apply);
            menu.DropDownOpening += delegate { input.Value = (decimal)StrokeWidth; };
            return menu;
        }

        private void SetStrokeWidth(decimal width)
        {
            StrokeWidth = (float)width;
            Raise(StrokeWidthChanged);
        }

        private static ToolStripButton CreateButton(string text, string tip)
        {
            return new ToolStripButton(text)
            {
                AccessibleName = text,
                AutoToolTip = false,
                ToolTipText = tip,
                DisplayStyle = ToolStripItemDisplayStyle.Text,
                ForeColor = Foreground,
                Margin = new Padding(0),
                Padding = new Padding(3, 2, 3, 2)
            };
        }

        private void SelectTool(ToolStripButton selected, AnnotationTool tool)
        {
            SelectedTool = tool;
            SetChecked(_toolButtons, selected);
            _lineMenu.BackColor = selected == null ? Highlight : Background;
            foreach (ToolStripMenuItem item in _lineMenu.DropDownItems)
            {
                item.Checked = (AnnotationTool)item.Tag == tool;
            }
            Raise(ToolChanged);
        }

        private void SelectColor(ToolStripButton selected, Color color)
        {
            SelectedColor = color;
            SetChecked(_colorButtons, selected);
            Raise(ColorChanged);
        }

        private static void SetChecked(ToolStripButton[] buttons, ToolStripButton selected)
        {
            foreach (ToolStripButton button in buttons)
            {
                button.Checked = ReferenceEquals(button, selected);
            }
        }

        private void Raise(EventHandler handler)
        {
            if (handler != null)
            {
                handler(this, EventArgs.Empty);
            }
        }

        private static Bitmap CreateSwatch(Color color)
        {
            Bitmap bitmap = new Bitmap(16, 16);
            using (Graphics graphics = Graphics.FromImage(bitmap))
            using (Brush brush = new SolidBrush(color))
            using (Pen pen = new Pen(Color.FromArgb(195, 208, 220)))
            {
                graphics.SmoothingMode = SmoothingMode.AntiAlias;
                graphics.FillEllipse(brush, 2, 2, 12, 12);
                graphics.DrawEllipse(pen, 2, 2, 12, 12);
            }
            return bitmap;
        }

        private static Bitmap CreateSaveIcon()
        {
            Bitmap bitmap = new Bitmap(16, 16);
            using (Graphics graphics = Graphics.FromImage(bitmap))
            using (Pen pen = new Pen(Color.FromArgb(145, 220, 255), 1.6f))
            {
                graphics.SmoothingMode = SmoothingMode.AntiAlias;
                graphics.DrawLine(pen, 8, 2, 8, 10);
                graphics.DrawLines(pen, new[] { new Point(5, 7), new Point(8, 10), new Point(11, 7) });
                graphics.DrawLines(pen, new[] { new Point(2, 10), new Point(2, 13), new Point(14, 13), new Point(14, 10) });
            }
            return bitmap;
        }

        private sealed class ToolbarColors : ProfessionalColorTable
        {
            public ToolbarColors() { UseSystemColors = false; }
            public override Color ToolStripGradientBegin { get { return Background; } }
            public override Color ToolStripGradientMiddle { get { return Background; } }
            public override Color ToolStripGradientEnd { get { return Background; } }
            public override Color ToolStripBorder { get { return Border; } }
            public override Color SeparatorDark { get { return Border; } }
            public override Color SeparatorLight { get { return Border; } }
            public override Color ButtonSelectedBorder { get { return Color.FromArgb(126, 200, 239); } }
            public override Color ButtonSelectedGradientBegin { get { return Highlight; } }
            public override Color ButtonSelectedGradientMiddle { get { return Highlight; } }
            public override Color ButtonSelectedGradientEnd { get { return Highlight; } }
            public override Color ButtonPressedGradientBegin { get { return Highlight; } }
            public override Color ButtonPressedGradientMiddle { get { return Highlight; } }
            public override Color ButtonPressedGradientEnd { get { return Highlight; } }
            public override Color ButtonCheckedGradientBegin { get { return Highlight; } }
            public override Color ButtonCheckedGradientMiddle { get { return Highlight; } }
            public override Color ButtonCheckedGradientEnd { get { return Highlight; } }
            public override Color ButtonCheckedHighlight { get { return Highlight; } }
        }
    }
}
