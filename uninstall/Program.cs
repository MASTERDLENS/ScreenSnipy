using System;
using System.Collections.Generic;
using System.ComponentModel;
using System.Diagnostics;
using System.IO;
using System.Reflection;
using System.Security;
using System.Security.Cryptography;
using System.Text;
using System.Threading;
using System.Windows.Forms;
using Microsoft.Win32;

[assembly: AssemblyTitle("SCREENSNIPY Uninstaller")]
[assembly: AssemblyProduct("SCREENSNIPY")]

namespace MiniSnip
{
    internal static class UninstallProgram
    {
        private const string FileManifest = "SCREENSNIPY.UninstallFiles";
        private const string StartupKey = @"Software\Microsoft\Windows\CurrentVersion\Run";
        private const string StartupName = "SCREENSNIPY";
        private const string InstanceMutex = "ScreenSnipy.SingleInstance";
        private static readonly string ApplicationFile = UiText.Choose("SCREENSNIPY.exe", "SCREENSNIPY-English.exe");
        private static readonly string OtherEditionFile = UiText.Choose("SCREENSNIPY-English.exe", "SCREENSNIPY.exe");
        private static readonly string Title = UiText.Choose("卸载 SCREENSNIPY", "Uninstall SCREENSNIPY");
        private static readonly string[] SharedFiles = { "LICENSE", "ScreenRecorderLib-LICENSE.txt", "ScreenRecorderLib.dll" };

        [STAThread]
        private static void Main()
        {
            Application.EnableVisualStyles();
            string uninstaller = Application.ExecutablePath;
            string directory = Path.GetDirectoryName(uninstaller);
            string application = Path.Combine(directory, ApplicationFile);

            try
            {
                Dictionary<string, string> installedFiles = ReadManifest();
                if (!MatchesPackage(application, installedFiles[ApplicationFile]))
                {
                    Show(UiText.Choose("请运行与此版本程序位于同一文件夹的 Uninstall.exe。",
                        "Run the Uninstall.exe packaged in the same folder as this edition."), MessageBoxIcon.Warning);
                    return;
                }

                string confirmation = UiText.Choose(
                    "移除此文件夹中的 SCREENSNIPY 程序文件？截图、录屏和个人设置会保留。",
                    "Remove SCREENSNIPY from this folder? Screenshots, recordings and personal settings will be kept.");
                if (MessageBox.Show(confirmation + Environment.NewLine + Environment.NewLine + directory, Title,
                    MessageBoxButtons.YesNo, MessageBoxIcon.Question, MessageBoxDefaultButton.Button2) != DialogResult.Yes)
                {
                    return;
                }

                // The normal app uses the same named mutex. Reserving it prevents new recording during removal.
                bool available;
                using (Mutex instance = new Mutex(false, InstanceMutex, out available))
                {
                    if (!available)
                    {
                        Show(UiText.Choose("请先从系统托盘退出 SCREENSNIPY，等录屏保存后再卸载。",
                            "Exit SCREENSNIPY from the notification area and let any recording finish before uninstalling."), MessageBoxIcon.Warning);
                        return;
                    }

                    RemoveStartupEntry(application);
                    RemovePackagedFiles(directory, installedFiles);
                    Show(UiText.Choose("SCREENSNIPY 已卸载。关闭此提示后将清理卸载程序。",
                        "SCREENSNIPY was uninstalled. Close this message to clean up the uninstaller."), MessageBoxIcon.Information);
                    if (!ScheduleSelfRemoval(uninstaller))
                    {
                        Show(UiText.Choose("关闭此提示后可以删除 Uninstall.exe。",
                            "Close this message, then you can delete Uninstall.exe."), MessageBoxIcon.Information);
                    }
                }
            }
            catch (Exception error)
            {
                if (!IsFileOperationError(error))
                {
                    throw;
                }
                Show(UiText.Choose("卸载无法完成。", "Uninstall could not finish.") + Environment.NewLine + error.Message,
                    MessageBoxIcon.Warning);
            }
        }

        private static Dictionary<string, string> ReadManifest()
        {
            Dictionary<string, string> hashes = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
            using (Stream manifest = Assembly.GetExecutingAssembly().GetManifestResourceStream(FileManifest))
            {
                if (manifest == null)
                {
                    throw new IOException(UiText.Choose("找不到卸载文件清单。", "The uninstall file manifest is missing."));
                }
                using (StreamReader reader = new StreamReader(manifest))
                {
                    string line;
                    while ((line = reader.ReadLine()) != null)
                    {
                        string[] fields = line.Split('|');
                        if (fields.Length == 2)
                        {
                            hashes.Add(fields[0], fields[1]);
                        }
                    }
                }
            }
            return hashes;
        }

        private static void RemovePackagedFiles(string directory, Dictionary<string, string> hashes)
        {
            if (!File.Exists(Path.Combine(directory, OtherEditionFile)))
            {
                foreach (string file in SharedFiles)
                {
                    string path = Path.Combine(directory, file);
                    if (MatchesPackage(path, hashes[file]))
                    {
                        File.Delete(path);
                    }
                }
            }

            string application = Path.Combine(directory, ApplicationFile);
            if (!MatchesPackage(application, hashes[ApplicationFile]))
            {
                throw new IOException(UiText.Choose("程序文件已改变。请对照安装目录后重试。",
                    "The application file changed. Check the install folder and try again."));
            }
            File.Delete(application);
        }

        private static bool MatchesPackage(string path, string expectedHash)
        {
            return File.Exists(path) && string.Equals(FileHash(path), expectedHash, StringComparison.OrdinalIgnoreCase);
        }

        private static string FileHash(string path)
        {
            using (FileStream file = File.OpenRead(path))
            using (SHA256 algorithm = SHA256.Create())
            {
                return BitConverter.ToString(algorithm.ComputeHash(file)).Replace("-", "");
            }
        }

        private static void RemoveStartupEntry(string executable)
        {
            using (RegistryKey run = Registry.CurrentUser.OpenSubKey(StartupKey, true))
            {
                if (run != null && StartupTargetMatches(run.GetValue(StartupName, null, RegistryValueOptions.DoNotExpandEnvironmentNames) as string, executable))
                {
                    run.DeleteValue(StartupName, false);
                }
            }
        }

        private static bool StartupTargetMatches(string value, string executable)
        {
            return string.Equals(value, "\"" + executable + "\"", StringComparison.OrdinalIgnoreCase);
        }

        private static bool ScheduleSelfRemoval(string executable)
        {
            try
            {
                return StartSelfRemoval(executable);
            }
            catch (Exception error)
            {
                if (!(IsFileOperationError(error) || error is Win32Exception))
                {
                    throw;
                }
                return false;
            }
        }

        private static bool IsFileOperationError(Exception error)
        {
            return error is IOException || error is UnauthorizedAccessException
                || error is SecurityException || error is CryptographicException;
        }

        private static bool StartSelfRemoval(string executable)
        {
            // Static code uses environment values as data and deletes one exact verified file after the UI exits.
            const string cleanup = @"
$path = $env:SCREENSNIPY_UNINSTALL_PATH
$expected = $env:SCREENSNIPY_UNINSTALL_HASH
$processId = [int]$env:SCREENSNIPY_UNINSTALL_PID
try {
    $owner = [Diagnostics.Process]::GetProcessById($processId)
    try {
        if (!$owner.WaitForExit(15000)) { exit }
    } finally { $owner.Dispose() }
} catch [ArgumentException] { }
if ([IO.Path]::IsPathRooted($path) -and [IO.File]::Exists($path)) {
    $file = [IO.File]::OpenRead($path)
    $sha = [Security.Cryptography.SHA256]::Create()
    try { $actual = [BitConverter]::ToString($sha.ComputeHash($file)).Replace('-', '') }
    finally { $sha.Dispose(); $file.Dispose() }
    if ($actual -eq $expected) { [IO.File]::Delete($path) }
}";
            string powershell = Path.Combine(Environment.SystemDirectory, @"WindowsPowerShell\v1.0\powershell.exe");
            ProcessStartInfo start = new ProcessStartInfo(powershell,
                "-NoLogo -NoProfile -NonInteractive -EncodedCommand " + Convert.ToBase64String(Encoding.Unicode.GetBytes(cleanup)));
            start.WorkingDirectory = Environment.SystemDirectory;
            start.CreateNoWindow = true;
            start.UseShellExecute = false;
            start.EnvironmentVariables["SCREENSNIPY_UNINSTALL_PATH"] = Path.GetFullPath(executable);
            start.EnvironmentVariables["SCREENSNIPY_UNINSTALL_HASH"] = FileHash(executable);
            using (Process current = Process.GetCurrentProcess())
            {
                start.EnvironmentVariables["SCREENSNIPY_UNINSTALL_PID"] = current.Id.ToString();
            }
            using (Process helper = Process.Start(start))
            {
                return helper != null;
            }
        }

        private static void Show(string message, MessageBoxIcon icon)
        {
            MessageBox.Show(message, Title, MessageBoxButtons.OK, icon);
        }
    }
}
