using System;
using System.ComponentModel;
using System.Threading;
using System.Windows.Forms;

namespace MiniSnip
{
    internal static class Program
    {
        [STAThread]
        private static void Main(string[] args)
        {
            bool createdNew;
            using (Mutex mutex = new Mutex(true, "MiniSnip.SingleInstance", out createdNew))
            {
                if (!createdNew)
                {
                    return;
                }

                NativeMethods.EnableBestEffortDpiAwareness();
                Application.EnableVisualStyles();
                Application.SetCompatibleTextRenderingDefault(false);

                HotkeyWindow hotkeyWindow;
                try
                {
                    hotkeyWindow = new HotkeyWindow();
                }
                catch (Win32Exception error)
                {
                    string message = error.NativeErrorCode == 1409
                        ? UiText.Choose("Alt + W 已被其他程序占用。释放这个快捷键后，再启动 MiniSnipy。",
                            "Alt + W is already in use. Free the shortcut and restart MiniSnipy.")
                        : UiText.Choose("无法注册 Alt + W。Windows 错误代码：{0}",
                            "Could not register Alt + W (Windows error {0}).");
                    MessageBox.Show(string.Format(message, error.NativeErrorCode), UiText.AppTitle,
                        MessageBoxButtons.OK, MessageBoxIcon.Warning);
                    return;
                }

                using (hotkeyWindow)
                {
                    Application.Run();
                }
            }
        }
    }
}
