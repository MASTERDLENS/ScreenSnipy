using System;
using System.Reflection;
using System.Threading;
using System.Windows.Forms;

[assembly: AssemblyTitle(MiniSnip.UiText.AppName)]
[assembly: AssemblyProduct(MiniSnip.UiText.AppName)]
[assembly: AssemblyVersion("1.0.2.0")]
[assembly: AssemblyFileVersion("1.0.2.0")]

namespace MiniSnip
{
    internal static class Program
    {
        [STAThread]
        private static void Main(string[] args)
        {
            bool createdNew;
            using (Mutex mutex = new Mutex(true, "ScreenSnipy.SingleInstance", out createdNew))
            {
                if (!createdNew)
                {
                    return;
                }

                NativeMethods.EnableBestEffortDpiAwareness();
                Application.EnableVisualStyles();
                Application.SetCompatibleTextRenderingDefault(false);

                using (var hotkeyWindow = new HotkeyWindow())
                {
                    Application.Run();
                }
            }
        }
    }
}
