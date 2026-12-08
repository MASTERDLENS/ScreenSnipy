using System;
using System.Drawing;
using System.Windows.Forms;

namespace MiniSnip
{
    internal sealed class RecordingRegionForm : Form
    {
        private const int BorderWidth = 4;
        private const int WsExNoActivate = 0x08000000;
        private readonly Rectangle _screenRegion;

        internal RecordingRegionForm(Rectangle screenRegion)
        {
            _screenRegion = screenRegion;
            AutoScaleMode = AutoScaleMode.None;
            BackColor = Color.FromArgb(231, 52, 52);
            FormBorderStyle = FormBorderStyle.None;
            ShowInTaskbar = false;
            StartPosition = FormStartPosition.Manual;
            TopMost = true;

            SetOutline(false);
        }

        protected override bool ShowWithoutActivation
        {
            get { return true; }
        }

        protected override CreateParams CreateParams
        {
            get
            {
                CreateParams parameters = base.CreateParams;
                parameters.ExStyle |= NativeMethods.WsExToolWindow | WsExNoActivate;
                return parameters;
            }
        }

        protected override void OnHandleCreated(EventArgs eventArgs)
        {
            base.OnHandleCreated(eventArgs);

            // Windows 10 2004 added capture exclusion. On older systems, keep the outline outside the crop.
            if (Environment.OSVersion.Version.Build >= 19041
                && NativeMethods.SetWindowDisplayAffinity(Handle, NativeMethods.WdaExcludeFromCapture))
            {
                SetOutline(true);
            }
        }

        private void SetOutline(bool canOverlapCapture)
        {
            Rectangle outer = Rectangle.Inflate(_screenRegion, BorderWidth, BorderWidth);
            outer.Intersect(Screen.FromRectangle(_screenRegion).Bounds);
            Rectangle inner = _screenRegion;
            if (canOverlapCapture)
            {
                // Move a display-edge border inward wherever there are no visible pixels outside the crop.
                Rectangle inset = Rectangle.Inflate(outer, -BorderWidth, -BorderWidth);
                inner.Intersect(inset);
            }

            Bounds = outer;
            Region outline = new Region(new Rectangle(Point.Empty, outer.Size));
            if (!inner.IsEmpty)
            {
                // The center is outside the native window region, so the underlying page stays interactive.
                inner.Offset(-outer.Left, -outer.Top);
                outline.Exclude(inner);
            }
            Region = outline;
        }
    }
}
