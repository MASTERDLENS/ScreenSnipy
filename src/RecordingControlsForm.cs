using System;
using System.Diagnostics;
using System.Drawing;
using System.Windows.Forms;

namespace MiniSnip
{
    internal sealed class RecordingControlsForm : Form
    {
        private readonly Rectangle _region;
        private readonly RecordingAudio _audio;
        private readonly Label _status;
        private readonly Button _stopButton;
        private readonly Timer _timer;
        private readonly Stopwatch _elapsed = new Stopwatch();
        private RecordingSession _session;
        private RecordingRegionForm _regionOutline;
        private bool _finished;
        private bool _stopWhenStarted;

        internal string OutputPath { get; private set; }
        internal bool Saved { get; private set; }

        internal RecordingControlsForm(Rectangle region, string path, RecordingAudio audio)
        {
            _region = region;
            OutputPath = path;
            _audio = audio;

            Text = UiText.AppName;
            Font = SystemFonts.MessageBoxFont;
            AutoScaleMode = AutoScaleMode.Dpi;
            AutoSize = true;
            AutoSizeMode = AutoSizeMode.GrowAndShrink;
            FormBorderStyle = FormBorderStyle.FixedToolWindow;
            StartPosition = FormStartPosition.Manual;
            ShowInTaskbar = false;
            TopMost = true;

            FlowLayoutPanel layout = new FlowLayoutPanel
            {
                AutoSize = true,
                AutoSizeMode = AutoSizeMode.GrowAndShrink,
                WrapContents = false,
                Padding = new Padding(8),
                Dock = DockStyle.Fill
            };
            _status = new Label
            {
                Text = UiText.Choose("正在准备录屏", "Starting recording"),
                AutoSize = true,
                Margin = new Padding(3, 8, 12, 3)
            };
            _stopButton = new Button { Text = UiText.Choose("停止并保存", "Stop and save"), AutoSize = true, Enabled = false };
            _stopButton.Click += delegate { RequestStop(); };
            layout.Controls.Add(_status);
            layout.Controls.Add(_stopButton);
            Controls.Add(layout);

            _timer = new Timer { Interval = 250 };
            _timer.Tick += delegate { UpdateElapsed(); };

            Rectangle workArea = Screen.FromRectangle(_region).WorkingArea;
            Size size = GetPreferredSize(Size.Empty);
            Location = new Point(Math.Max(workArea.Left, workArea.Right - size.Width - 12), workArea.Top + 12);
        }

        protected override bool ShowWithoutActivation
        {
            get { return true; }
        }

        protected override void OnShown(EventArgs eventArgs)
        {
            base.OnShown(eventArgs);
            NativeMethods.SetWindowDisplayAffinity(Handle, NativeMethods.WdaExcludeFromCapture);
            BeginInvoke((MethodInvoker)StartRecording);
        }

        internal void RequestStop()
        {
            if (_finished)
            {
                return;
            }
            if (_session == null)
            {
                _stopWhenStarted = true;
                return;
            }
            if (!_stopButton.Enabled)
            {
                return;
            }

            _stopButton.Enabled = false;
            _timer.Stop();
            _status.ForeColor = SystemColors.ControlText;
            _status.Text = UiText.Choose("正在保存 MP4", "Saving MP4");
            try
            {
                _session.Stop();
            }
            catch (Exception error)
            {
                Complete(error.Message);
            }
        }

        protected override void OnFormClosing(FormClosingEventArgs eventArgs)
        {
            base.OnFormClosing(eventArgs);
            if (!_finished && eventArgs.CloseReason != CloseReason.WindowsShutDown)
            {
                eventArgs.Cancel = true;
                RequestStop();
            }
        }

        protected override void Dispose(bool disposing)
        {
            if (disposing)
            {
                _timer.Dispose();
                CloseRegionOutline();
                if (_session != null)
                {
                    _session.Dispose();
                }
            }
            base.Dispose(disposing);
        }

        private void StartRecording()
        {
            try
            {
                _regionOutline = new RecordingRegionForm(_region);
                _regionOutline.Show();
                NativeMethods.DwmFlush();
                _session = new RecordingSession(_region, OutputPath, _audio);
                _session.Completed += delegate { QueueCompletion(null); };
                _session.Failed += (sender, error) => QueueCompletion(error.Message);
                _session.Start();

                _elapsed.Start();
                _status.ForeColor = Color.Firebrick;
                UpdateElapsed();
                _timer.Start();
                _stopButton.Enabled = true;
                if (_stopWhenStarted)
                {
                    RequestStop();
                }
            }
            catch (Exception error)
            {
                Complete(error.Message);
            }
        }

        private void UpdateElapsed()
        {
            _status.Text = UiText.Choose("● 正在录屏  ", "● Recording  ") + _elapsed.Elapsed.ToString(@"hh\:mm\:ss");
        }

        private void QueueCompletion(string failure)
        {
            try
            {
                BeginInvoke((MethodInvoker)delegate { Complete(failure); });
            }
            catch (InvalidOperationException)
            {
                // The window can lose its handle during Windows shutdown.
            }
        }

        private void Complete(string failure)
        {
            if (_finished || IsDisposed)
            {
                return;
            }

            _finished = true;
            _timer.Stop();
            CloseRegionOutline();
            Saved = failure == null;
            if (!Saved)
            {
                MessageBox.Show(this, UiText.Choose("录屏失败", "Recording failed") + Environment.NewLine + failure,
                    UiText.AppName, MessageBoxButtons.OK, MessageBoxIcon.Warning);
            }
            Close();
        }

        private void CloseRegionOutline()
        {
            if (_regionOutline != null)
            {
                _regionOutline.Dispose();
                _regionOutline = null;
            }
        }
    }
}
