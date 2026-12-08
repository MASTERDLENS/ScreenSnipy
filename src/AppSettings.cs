using System;
using System.Globalization;
using System.IO;
using System.Security;
using System.Windows.Forms;
using Microsoft.Win32;

namespace MiniSnip
{
    internal struct HotkeyShortcut : IEquatable<HotkeyShortcut>
    {
        private const Keys AllowedModifiers = Keys.Control | Keys.Alt | Keys.Shift;
        internal static readonly HotkeyShortcut DefaultCapture = new HotkeyShortcut(Keys.Alt | Keys.W);
        internal static readonly HotkeyShortcut DefaultRecording = new HotkeyShortcut(Keys.Alt | Keys.Shift | Keys.W);

        private readonly Keys _keyData;

        private HotkeyShortcut(Keys keyData)
        {
            _keyData = keyData;
        }

        internal uint Modifiers
        {
            get
            {
                uint modifiers = 0;
                if ((_keyData & Keys.Alt) != 0) { modifiers |= 0x0001; }
                if ((_keyData & Keys.Control) != 0) { modifiers |= 0x0002; }
                if ((_keyData & Keys.Shift) != 0) { modifiers |= 0x0004; }
                return modifiers;
            }
        }

        internal uint VirtualKey
        {
            get { return (uint)(_keyData & Keys.KeyCode); }
        }

        internal string Serialize()
        {
            return ((int)_keyData).ToString(CultureInfo.InvariantCulture);
        }

        internal static bool TryParse(string value, out HotkeyShortcut shortcut)
        {
            int keyData;
            if (int.TryParse(value, NumberStyles.Integer, CultureInfo.InvariantCulture, out keyData))
            {
                return TryCreate((Keys)keyData, out shortcut);
            }
            shortcut = default(HotkeyShortcut);
            return false;
        }

        internal static bool TryCreate(Keys keyData, out HotkeyShortcut shortcut)
        {
            Keys modifiers = keyData & Keys.Modifiers;
            Keys key = keyData & Keys.KeyCode;
            if ((modifiers & AllowedModifiers) == 0 || (modifiers & ~AllowedModifiers) != 0 || !IsPrimaryKey(key))
            {
                shortcut = default(HotkeyShortcut);
                return false;
            }

            shortcut = new HotkeyShortcut(keyData);
            return true;
        }

        private static bool IsPrimaryKey(Keys key)
        {
            // Accept ordinary keyboard keys, excluding modifier keys and the Windows-reserved F12.
            return (key >= Keys.A && key <= Keys.Z)
                || (key >= Keys.D0 && key <= Keys.D9)
                || (key >= Keys.NumPad0 && key <= Keys.Divide)
                || (key >= Keys.F1 && key <= Keys.F24 && key != Keys.F12)
                || (key >= Keys.PageUp && key <= Keys.Down)
                || (key >= Keys.OemSemicolon && key <= Keys.Oemtilde)
                || key == Keys.OemOpenBrackets || key == Keys.OemPipe || key == Keys.OemCloseBrackets
                || key == Keys.OemQuotes || key == Keys.OemBackslash || key == Keys.Space
                || key == Keys.Insert || key == Keys.Delete || key == Keys.PrintScreen;
        }

        public bool Equals(HotkeyShortcut other)
        {
            return _keyData == other._keyData;
        }

        public override bool Equals(object other)
        {
            return other is HotkeyShortcut && Equals((HotkeyShortcut)other);
        }

        public override int GetHashCode()
        {
            return (int)_keyData;
        }

        public override string ToString()
        {
            Keys key = _keyData & Keys.KeyCode;
            if (key == Keys.None)
            {
                return UiText.Choose("未设置", "Unassigned");
            }

            return ((_keyData & Keys.Control) != 0 ? "Ctrl + " : string.Empty)
                + ((_keyData & Keys.Alt) != 0 ? "Alt + " : string.Empty)
                + ((_keyData & Keys.Shift) != 0 ? "Shift + " : string.Empty)
                + new KeysConverter().ConvertToString(key);
        }
    }

    internal sealed class AppSettings
    {
        private const string SettingsKey = @"Software\SCREENSNIPY";
        private const string PreferencesValue = "Preferences";
        private const string RunKey = @"Software\Microsoft\Windows\CurrentVersion\Run";
        private const string RunValue = "SCREENSNIPY";

        internal HotkeyShortcut CaptureShortcut { get; set; }
        internal HotkeyShortcut RecordingShortcut { get; set; }
        internal string SaveDirectory { get; set; }

        private AppSettings()
        {
            CaptureShortcut = HotkeyShortcut.DefaultCapture;
            RecordingShortcut = HotkeyShortcut.DefaultRecording;
            SaveDirectory = string.Empty;
        }

        internal static AppSettings Load()
        {
            AppSettings settings = new AppSettings();
            string[] fields;
            try
            {
                using (RegistryKey key = Registry.CurrentUser.OpenSubKey(SettingsKey))
                {
                    fields = key == null ? null : key.GetValue(PreferencesValue) as string[];
                }
            }
            catch (SecurityException)
            {
                return settings;
            }
            catch (UnauthorizedAccessException)
            {
                return settings;
            }
            catch (IOException)
            {
                return settings;
            }

            if (fields == null || fields.Length < 2)
            {
                return settings;
            }

            HotkeyShortcut shortcut;
            if (HotkeyShortcut.TryParse(fields[0], out shortcut))
            {
                settings.CaptureShortcut = shortcut;
            }
            if (HotkeyShortcut.TryParse(fields[1], out shortcut))
            {
                settings.RecordingShortcut = shortcut;
            }
            if (settings.CaptureShortcut.Equals(settings.RecordingShortcut))
            {
                settings.CaptureShortcut = HotkeyShortcut.DefaultCapture;
                settings.RecordingShortcut = HotkeyShortcut.DefaultRecording;
            }
            if (fields.Length >= 3)
            {
                settings.SaveDirectory = fields[2];
            }

            return settings;
        }

        internal void Save()
        {
            using (RegistryKey key = Registry.CurrentUser.CreateSubKey(SettingsKey))
            {
                // One value keeps the two shortcuts and the destination together across interrupted writes.
                key.SetValue(PreferencesValue, new[]
                {
                    CaptureShortcut.Serialize(),
                    RecordingShortcut.Serialize(),
                    SaveDirectory ?? string.Empty
                }, RegistryValueKind.MultiString);
            }
        }

        internal bool IsStartWithWindows
        {
            get
            {
                using (RegistryKey key = Registry.CurrentUser.OpenSubKey(RunKey))
                {
                    return IsCurrentExecutableRegistered(key);
                }
            }
        }

        internal void SetStartWithWindows(bool enabled)
        {
            if (enabled)
            {
                string command = StartupCommand;
                if (command.Length > 260)
                {
                    throw new InvalidOperationException(UiText.Choose(
                        "程序路径太长。请将 SCREENSNIPY 移到路径较短的文件夹后再启用开机启动。",
                        "The program path is too long. Move SCREENSNIPY to a folder with a shorter path before enabling startup."));
                }
                using (RegistryKey key = Registry.CurrentUser.CreateSubKey(RunKey))
                {
                    key.SetValue(RunValue, command, RegistryValueKind.String);
                }
                return;
            }

            using (RegistryKey key = Registry.CurrentUser.OpenSubKey(RunKey, true))
            {
                if (IsCurrentExecutableRegistered(key))
                {
                    key.DeleteValue(RunValue, false);
                }
            }
        }

        private static string StartupCommand
        {
            get { return "\"" + Application.ExecutablePath + "\""; }
        }

        private static bool IsCurrentExecutableRegistered(RegistryKey key)
        {
            return key != null && string.Equals(key.GetValue(RunValue) as string, StartupCommand,
                StringComparison.OrdinalIgnoreCase);
        }
    }
}
