using System;
using System.Windows.Forms;
using Microsoft.Win32;

namespace KjanGamma
{
    /// <summary>"Start with Windows" through the current user's Run key.</summary>
    internal static class StartupRegistration
    {
        private const string RunKeyPath = @"Software\Microsoft\Windows\CurrentVersion\Run";
        private const string ValueName = "kjan-gamma";

        private static string Command => $"\"{Application.ExecutablePath}\" --tray";

        public static bool IsEnabled
        {
            get
            {
                try
                {
                    using var key = Registry.CurrentUser.OpenSubKey(RunKeyPath);
                    return key?.GetValue(ValueName) is string;
                }
                catch (Exception)
                {
                    return false;
                }
            }
        }

        public static bool TrySet(bool enable)
        {
            try
            {
                using var key = Registry.CurrentUser.CreateSubKey(RunKeyPath);
                if (enable) key.SetValue(ValueName, Command);
                else key.DeleteValue(ValueName, false);
                return true;
            }
            catch (Exception)
            {
                return false;
            }
        }
    }
}
