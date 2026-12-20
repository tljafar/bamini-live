using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Runtime.InteropServices;
using System.Text;

namespace BaminiLive
{
    /// <summary>
    /// Remembers Tamil/English mode per foreground application using Win32 SetWinEventHook (zero polling).
    /// Persists settings and per-app preferences to %APPDATA%\BaminiLive\settings.txt.
    /// </summary>
    public class PerAppManager : IDisposable
    {
        private const uint EVENT_SYSTEM_FOREGROUND = 0x0003;
        private const uint WINEVENT_OUTOFCONTEXT = 0x0000;
        private const uint WINEVENT_SKIPOWNPROCESS = 0x0002;
        private const uint PROCESS_QUERY_LIMITED_INFORMATION = 0x1000;

        private delegate void WinEventDelegate(
            IntPtr hWinEventHook, uint eventType, IntPtr hwnd,
            int idObject, int idChild, uint dwEventThread, uint dwmsEventTime);

        private readonly WinEventDelegate _winEventProc;
        private readonly GlobalBaminiHook _hook;
        private readonly Dictionary<string, bool> _appStates = new Dictionary<string, bool>(StringComparer.OrdinalIgnoreCase);
        private readonly string _settingsPath;

        private IntPtr _eventHook = IntPtr.Zero;
        private bool _perAppEnabled = true;
        private bool _showMiniBar = true;
        private double _miniBarX = double.NaN;
        private double _miniBarY = double.NaN;
        private bool _isAutoSwitching = false;
        private string _currentAppName = string.Empty;

        public double MiniBarX { get { return _miniBarX; } }
        public double MiniBarY { get { return _miniBarY; } }

        public void SaveMiniBarPosition(double x, double y)
        {
            _miniBarX = x;
            _miniBarY = y;
            SaveSettings();
        }

        public event Action<bool, string> ModeChangedWithContext;
        public event Action<bool> PerAppEnabledChanged;
        public event Action<bool> ShowMiniBarChanged;
        public event Action<string> ActiveAppChanged;
        public event Action AppStatesChanged;

        public bool ShowMiniBar
        {
            get { return _showMiniBar; }
            set
            {
                if (_showMiniBar != value)
                {
                    _showMiniBar = value;
                    SaveSettings();
                    var handler = ShowMiniBarChanged;
                    if (handler != null) handler(_showMiniBar);
                }
            }
        }

        public bool PerAppEnabled
        {
            get { return _perAppEnabled; }
            set
            {
                if (_perAppEnabled != value)
                {
                    _perAppEnabled = value;
                    SaveSettings();
                    var handler = PerAppEnabledChanged;
                    if (handler != null) handler(_perAppEnabled);
                }
            }
        }

        public string CurrentAppName
        {
            get { return _currentAppName; }
        }

        public PerAppManager(GlobalBaminiHook hook)
        {
            _hook = hook;
            _winEventProc = OnWinEvent;

            string appData = Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData);
            _settingsPath = Path.Combine(Path.Combine(appData, "BaminiLive"), "settings.txt");

            LoadSettings();
            _hook.EnabledChanged += OnHookEnabledChanged;
        }

        public void Start()
        {
            if (_eventHook != IntPtr.Zero) return;

            // Capture initial foreground app
            string initialApp = GetProcessNameFromHwnd(GetForegroundWindow());
            if (!string.IsNullOrEmpty(initialApp) && !IsSelfProcess(initialApp))
            {
                _currentAppName = initialApp;
                bool remembered;
                if (_perAppEnabled && _appStates.TryGetValue(initialApp, out remembered))
                {
                    _isAutoSwitching = true;
                    _hook.Enabled = remembered;
                    _isAutoSwitching = false;
                }
            }

            _eventHook = SetWinEventHook(
                EVENT_SYSTEM_FOREGROUND, EVENT_SYSTEM_FOREGROUND,
                IntPtr.Zero, _winEventProc, 0, 0,
                WINEVENT_OUTOFCONTEXT | WINEVENT_SKIPOWNPROCESS);
        }

        public void Stop()
        {
            if (_eventHook != IntPtr.Zero)
            {
                UnhookWinEvent(_eventHook);
                _eventHook = IntPtr.Zero;
            }
        }

        public void Dispose()
        {
            Stop();
            _hook.EnabledChanged -= OnHookEnabledChanged;
        }

        public Dictionary<string, bool> GetAppStatesSnapshot()
        {
            return new Dictionary<string, bool>(_appStates, StringComparer.OrdinalIgnoreCase);
        }

        public void ClearRememberedApps()
        {
            _appStates.Clear();
            SaveSettings();
            var handler = AppStatesChanged;
            if (handler != null) handler();
        }

        private void OnHookEnabledChanged(bool enabled)
        {
            if (_isAutoSwitching) return;

            // Manual toggle by user: remember for current external app
            string app = GetProcessNameFromHwnd(GetForegroundWindow());
            if (!string.IsNullOrEmpty(app) && !IsSelfProcess(app))
            {
                _currentAppName = app;
            }

            if (_perAppEnabled && !string.IsNullOrEmpty(_currentAppName))
            {
                _appStates[_currentAppName] = enabled;
                SaveSettings();
                var statesHandler = AppStatesChanged;
                if (statesHandler != null) statesHandler();
            }

            var handler = ModeChangedWithContext;
            if (handler != null) handler(enabled, _perAppEnabled ? _currentAppName : null);
        }

        private void OnWinEvent(
            IntPtr hWinEventHook, uint eventType, IntPtr hwnd,
            int idObject, int idChild, uint dwEventThread, uint dwmsEventTime)
        {
            if (hwnd == IntPtr.Zero) return;

            string appName = GetProcessNameFromHwnd(hwnd);
            if (string.IsNullOrEmpty(appName) || IsSelfProcess(appName)) return;

            if (string.Equals(appName, _currentAppName, StringComparison.OrdinalIgnoreCase))
            {
                return;
            }

            _currentAppName = appName;
            var appHandler = ActiveAppChanged;
            if (appHandler != null) appHandler(appName);

            if (!_perAppEnabled) return;

            bool targetState;
            if (!_appStates.TryGetValue(appName, out targetState))
            {
                // Unseen apps default to English (OFF) so Tamil mode stays scoped to apps where you turn it ON
                targetState = false;
            }

            if (_hook.Enabled != targetState)
            {
                _isAutoSwitching = true;
                try
                {
                    _hook.Enabled = targetState;
                }
                finally
                {
                    _isAutoSwitching = false;
                }

                var handler = ModeChangedWithContext;
                if (handler != null) handler(targetState, appName);
            }
        }

        private static bool IsSelfProcess(string processName)
        {
            return string.Equals(processName, "BaminiLive", StringComparison.OrdinalIgnoreCase);
        }

        private static string GetProcessNameFromHwnd(IntPtr hwnd)
        {
            if (hwnd == IntPtr.Zero) return null;

            uint pid;
            GetWindowThreadProcessId(hwnd, out pid);
            if (pid == 0) return null;

            // Try lightweight Win32 query first (works even for elevated apps where Process.GetProcessById fails)
            IntPtr hProcess = OpenProcess(PROCESS_QUERY_LIMITED_INFORMATION, false, pid);
            if (hProcess != IntPtr.Zero)
            {
                try
                {
                    var sb = new StringBuilder(512);
                    int size = sb.Capacity;
                    if (QueryFullProcessImageName(hProcess, 0, sb, ref size))
                    {
                        return Path.GetFileNameWithoutExtension(sb.ToString());
                    }
                }
                finally
                {
                    CloseHandle(hProcess);
                }
            }

            try
            {
                using (var proc = Process.GetProcessById((int)pid))
                {
                    return proc.ProcessName;
                }
            }
            catch
            {
                return null;
            }
        }

        private void LoadSettings()
        {
            try
            {
                if (!File.Exists(_settingsPath)) return;

                foreach (string rawLine in File.ReadAllLines(_settingsPath, Encoding.UTF8))
                {
                    string line = rawLine.Trim();
                    if (string.IsNullOrEmpty(line) || line.StartsWith("#")) continue;

                    int eq = line.IndexOf('=');
                    if (eq <= 0) continue;

                    string key = line.Substring(0, eq).Trim();
                    string val = line.Substring(eq + 1).Trim();

                    if (string.Equals(key, "PerAppEnabled", StringComparison.OrdinalIgnoreCase))
                    {
                        bool parsed;
                        if (bool.TryParse(val, out parsed)) _perAppEnabled = parsed;
                    }
                    else if (string.Equals(key, "ShowMiniBar", StringComparison.OrdinalIgnoreCase))
                    {
                        bool parsed;
                        if (bool.TryParse(val, out parsed)) _showMiniBar = parsed;
                    }
                    else if (string.Equals(key, "MiniBarX", StringComparison.OrdinalIgnoreCase))
                    {
                        double parsed;
                        if (double.TryParse(val, System.Globalization.NumberStyles.Float, System.Globalization.CultureInfo.InvariantCulture, out parsed))
                            _miniBarX = parsed;
                    }
                    else if (string.Equals(key, "MiniBarY", StringComparison.OrdinalIgnoreCase))
                    {
                        double parsed;
                        if (double.TryParse(val, System.Globalization.NumberStyles.Float, System.Globalization.CultureInfo.InvariantCulture, out parsed))
                            _miniBarY = parsed;
                    }
                    else if (key.StartsWith("App:", StringComparison.OrdinalIgnoreCase))
                    {
                        string appName = key.Substring(4).Trim();
                        bool state;
                        if (!string.IsNullOrEmpty(appName) && bool.TryParse(val, out state))
                        {
                            _appStates[appName] = state;
                        }
                    }
                }
            }
            catch
            {
                // Ignore corrupt/unreadable settings file
            }
        }

        private void SaveSettings()
        {
            try
            {
                string dir = Path.GetDirectoryName(_settingsPath);
                if (!Directory.Exists(dir)) Directory.CreateDirectory(dir);

                var sb = new StringBuilder();
                sb.AppendLine("# BaminiLive Settings");
                sb.AppendLine("PerAppEnabled=" + _perAppEnabled);
                sb.AppendLine("ShowMiniBar=" + _showMiniBar);
                if (!double.IsNaN(_miniBarX) && !double.IsNaN(_miniBarY))
                {
                    sb.AppendLine("MiniBarX=" + _miniBarX.ToString(System.Globalization.CultureInfo.InvariantCulture));
                    sb.AppendLine("MiniBarY=" + _miniBarY.ToString(System.Globalization.CultureInfo.InvariantCulture));
                }
                foreach (var kv in _appStates)
                {
                    sb.AppendLine("App:" + kv.Key + "=" + kv.Value);
                }
                File.WriteAllText(_settingsPath, sb.ToString(), Encoding.UTF8);
            }
            catch
            {
                // Non-fatal if settings path is read-only
            }
        }

        [DllImport("user32.dll")]
        private static extern IntPtr SetWinEventHook(
            uint eventMin, uint eventMax, IntPtr hmodWinEventProc,
            WinEventDelegate lpfnWinEventProc, uint idProcess, uint idThread, uint dwFlags);

        [DllImport("user32.dll")]
        private static extern bool UnhookWinEvent(IntPtr hWinEventHook);

        [DllImport("user32.dll")]
        private static extern IntPtr GetForegroundWindow();

        [DllImport("user32.dll", SetLastError = true)]
        private static extern uint GetWindowThreadProcessId(IntPtr hWnd, out uint lpdwProcessId);

        [DllImport("kernel32.dll", SetLastError = true)]
        private static extern IntPtr OpenProcess(uint dwDesiredAccess, bool bInheritHandle, uint dwProcessId);

        [DllImport("kernel32.dll", SetLastError = true)]
        private static extern bool CloseHandle(IntPtr hObject);

        [DllImport("kernel32.dll", SetLastError = true, CharSet = CharSet.Unicode)]
        private static extern bool QueryFullProcessImageName(IntPtr hProcess, int dwFlags, StringBuilder lpExeName, ref int lpdwSize);
    }
}
