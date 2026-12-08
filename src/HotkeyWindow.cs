using System;
using System.Drawing;
using System.IO;
using System.Runtime.InteropServices;
using System.Windows.Forms;

namespace MiniSnip
{
    internal sealed class HotkeyWindow : NativeWindow, IDisposable
    {
        private const int CaptureHotkeyId = 0x4D53;
        private const int RecordingHotkeyId = 0x4D54;
        private const uint ModNoRepeat = 0x4000;

        private readonly AppSettings _settings;
        private readonly Icon _appIcon;
        private readonly NotifyIcon _trayIcon;
        private readonly ContextMenuStrip _trayMenu;
        private readonly ToolStripMenuItem _captureItem;
        private readonly ToolStripMenuItem _recordItem;
        private readonly ToolStripMenuItem _startWithWindowsItem;
        private CaptureOverlayForm _overlay;
        private RecordingControlsForm _recording;
        private int _captureRegistration;
        private int _recordingRegistration;
        private bool _settingsDialogOpen;
        private bool _exitAfterRecording;
        private bool _disposed;

        internal HotkeyWindow()
        {
            _settings = AppSettings.Load();
            CreateHandle(new CreateParams());

            _trayMenu = new ContextMenuStrip();
            _captureItem = AddMenuItem(string.Empty, delegate { ShowOverlay(false); });
            _recordItem = AddMenuItem(string.Empty, delegate { ShowOverlay(true); });
            _trayMenu.Items.Add(new ToolStripSeparator());
            AddMenuItem(UiText.Choose("修改截图快捷键…", "Change screenshot shortcut…"), delegate { ChangeShortcut(false); });
            AddMenuItem(UiText.Choose("修改录屏快捷键…", "Change recording shortcut…"), delegate { ChangeShortcut(true); });
            AddMenuItem(UiText.Choose("常用保存位置…", "Default save folder…"), ChooseSaveFolder);
            _startWithWindowsItem = AddMenuItem(UiText.Choose("开机自动启动", "Start with Windows"), ToggleStartup);
            _trayMenu.Opening += delegate { RefreshStartupState(); };
            _trayMenu.Items.Add(new ToolStripSeparator());
            AddMenuItem(UiText.Choose("退出", "Exit"), Exit);

            _appIcon = Icon.ExtractAssociatedIcon(Application.ExecutablePath);
            _trayIcon = new NotifyIcon
            {
                Icon = _appIcon ?? SystemIcons.Application,
                Text = UiText.AppName,
                ContextMenuStrip = _trayMenu,
                Visible = true
            };
            _trayIcon.DoubleClick += delegate { ShowOverlay(false); };

            _captureRegistration = RegisterShortcut(_settings.CaptureShortcut, CaptureHotkeyId);
            _recordingRegistration = RegisterShortcut(_settings.RecordingShortcut, RecordingHotkeyId);
            RefreshShortcutLabels();
            if (_captureRegistration == 0 || _recordingRegistration == 0)
            {
                _trayIcon.ShowBalloonTip(5000, UiText.AppName,
                    UiText.Choose("快捷键被占用。右击托盘图标可更改快捷键。", "A shortcut is unavailable. Right-click the tray icon to change it."),
                    ToolTipIcon.Warning);
            }
        }

        protected override void WndProc(ref Message message)
        {
            if (!_settingsDialogOpen && message.Msg == NativeMethods.WmHotkey)
            {
                int id = message.WParam.ToInt32();
                if (id == _captureRegistration || id == _recordingRegistration)
                {
                    ShowOverlay(id == _recordingRegistration);
                }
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
            if (_appIcon != null)
            {
                _appIcon.Dispose();
            }
            ReleaseShortcut(_captureRegistration);
            ReleaseShortcut(_recordingRegistration);
            DestroyHandle();
        }

        private ToolStripMenuItem AddMenuItem(string label, Action action)
        {
            var item = new ToolStripMenuItem(label);
            item.Click += delegate { action(); };
            _trayMenu.Items.Add(item);
            return item;
        }

        private void RefreshShortcutLabels()
        {
            _captureItem.Text = UiText.Choose("截图", "Screenshot");
            _captureItem.ShortcutKeyDisplayString = _captureRegistration == 0 ? string.Empty : _settings.CaptureShortcut.ToString();
            _recordItem.Text = UiText.Choose("录屏", "Record screen");
            _recordItem.ShortcutKeyDisplayString = _recordingRegistration == 0 ? string.Empty : _settings.RecordingShortcut.ToString();
        }

        private int RegisterShortcut(HotkeyShortcut shortcut, int id)
        {
            return NativeMethods.RegisterHotKey(Handle, id, shortcut.Modifiers | ModNoRepeat, shortcut.VirtualKey) ? id : 0;
        }

        private void ReleaseShortcut(int id)
        {
            if (id != 0)
            {
                NativeMethods.UnregisterHotKey(Handle, id);
            }
        }

        private IWin32Window DialogOwner
        {
            get { return (IWin32Window)_recording ?? _overlay; }
        }

        private void ChangeShortcut(bool recording)
        {
            HotkeyShortcut current = recording ? _settings.RecordingShortcut : _settings.CaptureShortcut;
            HotkeyShortcut other = recording ? _settings.CaptureShortcut : _settings.RecordingShortcut;
            string title = recording
                ? UiText.Choose("修改录屏快捷键", "Change recording shortcut")
                : UiText.Choose("修改截图快捷键", "Change screenshot shortcut");

            _settingsDialogOpen = true;
            try
            {
                using (var dialog = new ShortcutDialog(title, current))
                {
                    if (dialog.ShowDialog(DialogOwner) != DialogResult.OK)
                    {
                        return;
                    }

                    HotkeyShortcut selected = dialog.SelectedShortcut;
                    if (selected.Equals(other))
                    {
                        ShowSettingsError(UiText.Choose("截图和录屏需要使用不同的快捷键。", "Use different shortcuts for screenshots and recording."));
                        return;
                    }

                    int oldId = recording ? _recordingRegistration : _captureRegistration;
                    if (oldId != 0 && selected.Equals(current))
                    {
                        return;
                    }

                    // Reserve the new shortcut before releasing the old one.
                    int baseId = recording ? RecordingHotkeyId : CaptureHotkeyId;
                    int newId = RegisterShortcut(selected, oldId == baseId ? baseId + 2 : baseId);
                    if (newId == 0)
                    {
                        int error = Marshal.GetLastWin32Error();
                        ShowSettingsError(error == 1409
                            ? UiText.Choose("该快捷键已被占用。请选择另一组按键。", "That shortcut is in use. Choose another combination.")
                            : string.Format(UiText.Choose("无法注册快捷键（Windows 错误 {0}）。", "Could not register the shortcut (Windows error {0})."), error));
                        return;
                    }

                    SetShortcut(recording, selected);
                    if (!TrySavePreferences())
                    {
                        SetShortcut(recording, current);
                        ReleaseShortcut(newId);
                        return;
                    }

                    ReleaseShortcut(oldId);
                    if (recording)
                    {
                        _recordingRegistration = newId;
                    }
                    else
                    {
                        _captureRegistration = newId;
                    }
                    RefreshShortcutLabels();
                }
            }
            finally
            {
                _settingsDialogOpen = false;
            }
        }

        private void SetShortcut(bool recording, HotkeyShortcut shortcut)
        {
            if (recording)
            {
                _settings.RecordingShortcut = shortcut;
            }
            else
            {
                _settings.CaptureShortcut = shortcut;
            }
        }

        private void ChooseSaveFolder()
        {
            using (var dialog = new FolderBrowserDialog
            {
                Description = UiText.Choose("选择截图和录屏的默认保存目录", "Choose the default folder for screenshots and recordings"),
                SelectedPath = Directory.Exists(_settings.SaveDirectory) ? _settings.SaveDirectory : string.Empty
            })
            {
                _settingsDialogOpen = true;
                try
                {
                    if (dialog.ShowDialog(DialogOwner) == DialogResult.OK)
                    {
                        string previous = _settings.SaveDirectory;
                        _settings.SaveDirectory = dialog.SelectedPath;
                        if (!TrySavePreferences())
                        {
                            _settings.SaveDirectory = previous;
                        }
                        else if (_overlay != null)
                        {
                            _overlay.SaveDirectory = _settings.SaveDirectory;
                        }
                    }
                }
                finally
                {
                    _settingsDialogOpen = false;
                }
            }
        }

        private void RefreshStartupState()
        {
            try
            {
                _startWithWindowsItem.Checked = _settings.IsStartWithWindows;
                _startWithWindowsItem.Enabled = true;
            }
            catch (UnauthorizedAccessException)
            {
                _startWithWindowsItem.Enabled = false;
            }
            catch (System.Security.SecurityException)
            {
                _startWithWindowsItem.Enabled = false;
            }
            catch (IOException)
            {
                _startWithWindowsItem.Enabled = false;
            }
        }

        private void ToggleStartup()
        {
            try
            {
                _settings.SetStartWithWindows(!_settings.IsStartWithWindows);
                _startWithWindowsItem.Checked = _settings.IsStartWithWindows;
            }
            catch (Exception error)
            {
                ShowSettingsError(error.Message);
            }
        }

        private bool TrySavePreferences()
        {
            try
            {
                _settings.Save();
                return true;
            }
            catch (Exception error)
            {
                ShowSettingsError(error.Message);
                return false;
            }
        }

        private void ShowSettingsError(string message)
        {
            MessageBox.Show(DialogOwner, message, UiText.AppName, MessageBoxButtons.OK, MessageBoxIcon.Warning);
        }

        private void ShowOverlay(bool recording)
        {
            if (_recording != null)
            {
                _recording.Activate();
                return;
            }

            if (_overlay == null)
            {
                _overlay = new CaptureOverlayForm(_settings.SaveDirectory);
                _overlay.RecordingRequested += StartRecording;
                _overlay.FormClosed += delegate { _overlay = null; };
                _overlay.Show();
            }
            _overlay.Activate();
            _overlay.SetRecordingMode(recording);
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
