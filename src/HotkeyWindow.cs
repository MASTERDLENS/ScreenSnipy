using System;
using System.ComponentModel;
using System.Windows.Forms;

namespace MiniSnip
{
    internal sealed class HotkeyWindow : NativeWindow, IDisposable
    {
        private const int HotkeyId = 0x4D53;

        private CaptureOverlayForm _overlay;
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
            if (_overlay != null && !_overlay.IsDisposed)
            {
                _overlay.Close();
            }

            NativeMethods.UnregisterHotKey(Handle, HotkeyId);
            DestroyHandle();
        }

        private void ShowOverlay()
        {
            if (_overlay != null && !_overlay.IsDisposed)
            {
                _overlay.Activate();
                return;
            }

            _overlay = new CaptureOverlayForm();
            _overlay.FormClosed += OnOverlayClosed;
            _overlay.Show();
            _overlay.Activate();
        }

        private void OnOverlayClosed(object sender, FormClosedEventArgs eventArgs)
        {
            _overlay.Dispose();
            _overlay = null;
        }
    }
}
