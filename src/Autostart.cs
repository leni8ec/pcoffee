using System;
using System.IO;
using System.Windows.Forms;
using Microsoft.Win32;

namespace Pcoffee
{
    internal static class Autostart
    {
        private const string RunKeyPath = @"Software\Microsoft\Windows\CurrentVersion\Run";
        private const string ValueName = "pcoffee";

        public static string TrayExecutable()
        {
            string exe = Application.ExecutablePath;
            string dir = Path.GetDirectoryName(exe);
            if (string.IsNullOrEmpty(dir)) return exe;
            string tray = Path.Combine(dir, "pcoffee.exe");
            return File.Exists(tray) ? tray : exe;
        }

        public static string BuildCommand(string exePath)
        {
            return "\"" + exePath + "\" --tray";
        }

        public static bool IsEnabled()
        {
            try
            {
                using (RegistryKey key = Registry.CurrentUser.OpenSubKey(RunKeyPath, false))
                {
                    if (key == null) return false;
                    string value = key.GetValue(ValueName) as string;
                    return !string.IsNullOrEmpty(value);
                }
            }
            catch (Exception)
            {
                return false;
            }
        }

        public static void Enable()
        {
            using (RegistryKey key = Registry.CurrentUser.CreateSubKey(RunKeyPath))
            {
                if (key == null) throw new InvalidOperationException(Loc.T("errAutostartKey"));
                key.SetValue(ValueName, BuildCommand(TrayExecutable()), RegistryValueKind.String);
            }
        }

        public static void Disable()
        {
            using (RegistryKey key = Registry.CurrentUser.OpenSubKey(RunKeyPath, true))
            {
                if (key == null) return;
                key.DeleteValue(ValueName, false);
            }
        }
    }
}
