using Microsoft.Win32;
using System.Diagnostics;

namespace CalRunrilla
{
    internal class ProcessFile
    {
        static readonly string keybase = @"SOFTWARE\Microsoft\Windows\CurrentVersion\App Paths";
        public static void KillProcess(string app, string file)
        {
            Process[] processes = Process.GetProcessesByName(app);
            foreach (Process p in processes)
            {
                if (p.MainWindowTitle.Contains(file))
                {
                    p.CloseMainWindow();
                    Thread.Sleep(250);
                }
            }
        }
        public static void RunFile(string app, string file)
        {
            app = GetPathForExe(app);
            Process process = new Process();
            ProcessStartInfo procInfo = new ProcessStartInfo()
            {
                FileName = app,
                Arguments = Path.Combine(file),
            };
            process.StartInfo = procInfo;
            process.Start();
        }
        private static string GetPathForExe(string app)
        {
            if (!OperatingSystem.IsWindows())
                return app;

            if (app.ToLower().EndsWith(".exe") == false)
                app += ".exe";

            RegistryKey localMachine = Registry.LocalMachine;
            RegistryKey? fileKey = localMachine.OpenSubKey(string.Format(@$"{keybase}\{app}"));
            object? result = null;
            if (fileKey != null)
            {
                result = fileKey.GetValue(string.Empty);
                fileKey.Close();
            }
            if (result == null)
                return app;
            return (string)result;
        }
    }
}
