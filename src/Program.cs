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
                        ? "Alt + W 已被其他程序占用。释放这个快捷键后，再启动 MiniSnipy。"
                        : "无法注册 Alt + W。Windows 错误代码：" + error.NativeErrorCode;
                    MessageBox.Show(message, "MiniSnipy · 截图标注", MessageBoxButtons.OK, MessageBoxIcon.Warning);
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
