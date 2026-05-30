using System;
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

                using (HotkeyWindow hotkeyWindow = new HotkeyWindow())
                {
                    Application.Run();
                }
            }
        }
    }
}
