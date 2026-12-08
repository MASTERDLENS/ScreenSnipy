using System;
using System.ComponentModel;
using System.Drawing;
using System.Windows.Forms;

namespace MiniSnip
{
    internal sealed class HotkeyWindow : NativeWindow, IDisposable
    {
        private const int HotkeyId = 0x4D53;

        private readonly NotifyIcon _trayIcon;
        private readonly ContextMenuStrip _trayMenu;
        private CaptureOverlayForm _overlay;
        private RecordingControlsForm _recording;
        private bool _exitAfterRecording;
        private bool _disposed;

        internal HotkeyWindow()
        {
            CreateHandle(new CreateParams());
            if (!NativeMethods.RegisterHotKey(Handle, HotkeyId, NativeMethods.ModAlt, NativeMethods.VkW))
            {
                int error = System.Runtime.InteropServices.Marshal.GetLastWin32Error();
                DestroyHandle();
                throw new Win32Exception(error, "Unable to register the Alt + W shortcut.");
            }

            _trayMenu = new ContextMenuStrip();
            _trayMenu.Items.Add(UiText.Choose("截图或录屏 (Alt + W)", "Capture or record (Alt + W)"), null, delegate { ShowOverlay(); });
            _trayMenu.Items.Add(UiText.Choose("退出", "Exit"), null, delegate { Exit(); });
            _trayIcon = new NotifyIcon
            {
                Icon = SystemIcons.Application,
                Text = UiText.AppName,
                ContextMenuStrip = _trayMenu,
                Visible = true
            };
            _trayIcon.DoubleClick += delegate { ShowOverlay(); };
        }

        protected override void WndProc(ref Message message)
        {
            if (message.Msg == NativeMethods.WmHotkey && message.WParam.ToInt32() == HotkeyId)
            {
                ShowOverlay();
            }

            base.WndProc(ref message);
        }

        public void Dispose()
        {
            if (_disposed)
            {
                return;
            }

            _disposed = true;
            if (_overlay != null)
            {
                _overlay.Dispose();
            }
            if (_recording != null)
            {
                _recording.Dispose();
            }
            _trayIcon.Dispose();
            _trayMenu.Dispose();
            NativeMethods.UnregisterHotKey(Handle, HotkeyId);
            DestroyHandle();
        }

        private void ShowOverlay()
        {
            if (_recording != null)
            {
                _recording.Activate();
                return;
            }

            if (_overlay != null)
            {
                _overlay.Activate();
                return;
            }

            _overlay = new CaptureOverlayForm();
            _overlay.RecordingRequested += StartRecording;
            _overlay.FormClosed += delegate { _overlay = null; };
            _overlay.Show();
            _overlay.Activate();
        }

        private void StartRecording(Rectangle region, string path, RecordingAudio audio)
        {
            _overlay.Close();
            _recording = new RecordingControlsForm(region, path, audio);
            _recording.FormClosed += OnRecordingClosed;
            _recording.Show();
        }

        private void OnRecordingClosed(object sender, FormClosedEventArgs eventArgs)
        {
            RecordingControlsForm recording = _recording;
            _recording = null;

            if (_exitAfterRecording)
            {
                Application.ExitThread();
                return;
            }

            if (recording.Saved)
            {
                _trayIcon.ShowBalloonTip(3500, UiText.Choose("录屏已保存", "Recording saved"), recording.OutputPath, ToolTipIcon.Info);
            }
        }

        private void Exit()
        {
            if (_recording != null)
            {
                _exitAfterRecording = true;
                _recording.RequestStop();
                return;
            }

            Application.ExitThread();
        }
    }
}
