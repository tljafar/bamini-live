using System;
using System.IO;
using System.Reflection;
using System.Text;
using Microsoft.Win32;

namespace BaminiLive
{
    /// <summary>
    /// Manages per-user Windows Startup registry entry (HKCU\...\Run — no admin rights required).
    /// </summary>
    public static class StartupManager
    {
        private const string RunKeyPath = @"Software\Microsoft\Windows\CurrentVersion\Run";
        private const string ValueName = "BaminiLive";

        public static bool IsEnabled()
        {
            try
            {
                using (var key = Registry.CurrentUser.OpenSubKey(RunKeyPath, false))
                {
                    if (key == null) return false;
                    object val = key.GetValue(ValueName);
                    return val != null && !string.IsNullOrEmpty(val.ToString());
                }
            }
            catch
            {
                return false;
            }
        }

        public static bool SetEnabled(bool enable)
        {
            try
            {
                using (var key = Registry.CurrentUser.OpenSubKey(RunKeyPath, true))
                {
                    if (key == null) return false;
                    if (enable)
                    {
                        string exePath = Assembly.GetExecutingAssembly().Location;
                        key.SetValue(ValueName, "\"" + exePath + "\"");
                    }
                    else
                    {
                        if (key.GetValue(ValueName) != null)
                        {
                            key.DeleteValue(ValueName, false);
                        }
                    }
                    return true;
                }
            }
            catch (Exception ex)
            {
                AppLogger.LogError("StartupManager.SetEnabled", ex);
                return false;
            }
        }
    }

    /// <summary>
    /// Lightweight crash & error logger writing to %APPDATA%\BaminiLive\error.log.
    /// </summary>
    public static class AppLogger
    {
        public static string LogPath
        {
            get
            {
                string appData = Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData);
                return Path.Combine(Path.Combine(appData, "BaminiLive"), "error.log");
            }
        }

        public static void LogError(string context, Exception ex)
        {
            try
            {
                string path = LogPath;
                string dir = Path.GetDirectoryName(path);
                if (!Directory.Exists(dir)) Directory.CreateDirectory(dir);

                var sb = new StringBuilder();
                sb.AppendLine("[" + DateTime.Now.ToString("yyyy-MM-dd HH:mm:ss") + "] " + context);
                if (ex != null)
                {
                    sb.AppendLine(ex.ToString());
                }
                sb.AppendLine(new string('-', 60));

                File.AppendAllText(path, sb.ToString(), Encoding.UTF8);
            }
            catch
            {
                // Never throw from logger
            }
        }
    }
}
