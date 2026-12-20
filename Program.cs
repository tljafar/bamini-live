using System;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Runtime.InteropServices;
using System.Threading;
using System.Windows;
using WinForms = System.Windows.Forms;

namespace BaminiLive
{
    internal static class Program
    {
        private static Mutex _singleInstanceMutex;

        [STAThread]
        private static void Main()
        {
            bool createdNew;
            _singleInstanceMutex = new Mutex(true, "BaminiLive_SingleInstance_Mutex", out createdNew);
            if (!createdNew)
            {
                WinForms.MessageBox.Show(
                    "Bamini Live is already running in your system tray.\nPress F9 or Ctrl+Shift+B to toggle Tamil typing.",
                    "Bamini Live",
                    WinForms.MessageBoxButtons.OK,
                    WinForms.MessageBoxIcon.Information);
                return;
            }

            var app = new Application
            {
                ShutdownMode = ShutdownMode.OnExplicitShutdown
            };

            BaminiAppHost host = null;
            AppDomain.CurrentDomain.UnhandledException += (s, e) =>
            {
                AppLogger.LogError("UnhandledException", e.ExceptionObject as Exception);
                if (host != null) { try { host.Dispose(); } catch { } }
            };
            app.DispatcherUnhandledException += (s, e) =>
            {
                AppLogger.LogError("DispatcherUnhandledException", e.Exception);
                e.Handled = true;
            };

            using (host = new BaminiAppHost(app))
            {
                host.Start();
                app.Run();
            }
        }
    }

    internal class BaminiAppHost : IDisposable
    {
        private readonly Application _app;
        private readonly BaminiEngine _engine;
        private readonly GlobalBaminiHook _hook;
        private readonly PerAppManager _perApp;
        private readonly FloatingMiniBar _miniBar;
        private readonly WinForms.NotifyIcon _trayIcon;
        private readonly WinForms.ToolStripMenuItem _toggleItem;
        private readonly WinForms.ToolStripMenuItem _miniBarItem;
        private readonly WinForms.ToolStripMenuItem _perAppItem;
        private readonly Icon _iconOn;
        private readonly Icon _iconOff;
        private MainWindow _mainWindow;

        public BaminiAppHost(Application app)
        {
            _app = app;
            _engine = new BaminiEngine();
            _hook = new GlobalBaminiHook(_engine);
            _perApp = new PerAppManager(_hook);

            _iconOn = CreateTrayIcon("\u0BA4", Color.FromArgb(14, 42, 46), Color.FromArgb(35, 220, 188), Color.FromArgb(235, 255, 250)); // த
            _iconOff = CreateTrayIcon("EN", Color.FromArgb(32, 36, 46), Color.FromArgb(100, 112, 132), Color.FromArgb(205, 214, 228));

            _miniBar = new FloatingMiniBar(_perApp.MiniBarX, _perApp.MiniBarY);
            _miniBar.ToggleRequested += () => _hook.Enabled = !_hook.Enabled;
            _miniBar.OpenMainRequested += ShowMainWindow;
            _miniBar.HideRequested += () => _perApp.ShowMiniBar = false;
            _miniBar.PositionChanged += (x, y) => _perApp.SaveMiniBarPosition(x, y);

            var menu = new WinForms.ContextMenuStrip();
            _toggleItem = new WinForms.ToolStripMenuItem("Bamini Live: ON  (F9 / Ctrl+Shift+B)");
            _toggleItem.Click += (s, e) => _hook.Enabled = !_hook.Enabled;

            _miniBarItem = new WinForms.ToolStripMenuItem("Show Floating Mini-Bar")
            {
                CheckOnClick = true,
                Checked = _perApp.ShowMiniBar
            };
            _miniBarItem.CheckedChanged += (s, e) => _perApp.ShowMiniBar = _miniBarItem.Checked;

            _perAppItem = new WinForms.ToolStripMenuItem("Per-App Auto-Toggle")
            {
                CheckOnClick = true,
                Checked = _perApp.PerAppEnabled
            };
            _perAppItem.CheckedChanged += (s, e) => _perApp.PerAppEnabled = _perAppItem.Checked;

            var startupItem = new WinForms.ToolStripMenuItem("Start with Windows")
            {
                CheckOnClick = true,
                Checked = StartupManager.IsEnabled()
            };
            startupItem.CheckedChanged += (s, e) => StartupManager.SetEnabled(startupItem.Checked);

            var openWindowItem = new WinForms.ToolStripMenuItem("Open Bamini Live Window...");
            openWindowItem.Click += (s, e) => ShowMainWindow();

            var exitItem = new WinForms.ToolStripMenuItem("Exit");
            exitItem.Click += (s, e) => _app.Shutdown();

            menu.Items.Add(_toggleItem);
            menu.Items.Add(_miniBarItem);
            menu.Items.Add(_perAppItem);
            menu.Items.Add(startupItem);
            menu.Items.Add(openWindowItem);
            menu.Items.Add(new WinForms.ToolStripSeparator());
            menu.Items.Add(exitItem);

            _trayIcon = new WinForms.NotifyIcon
            {
                Icon = _iconOn,
                Text = "Bamini Live: ON (\u0BA4\u0BAE\u0BBF\u0BB4\u0BCD) — F9 / Ctrl+Shift+B",
                ContextMenuStrip = menu,
                Visible = true
            };

            _trayIcon.MouseClick += (s, e) =>
            {
                if (e.Button == WinForms.MouseButtons.Left)
                {
                    _hook.Enabled = !_hook.Enabled;
                }
            };
            _trayIcon.DoubleClick += (s, e) => ShowMainWindow();

            _hook.EnabledChanged += OnEnabledChanged;
            _perApp.PerAppEnabledChanged += enabled =>
            {
                if (_perAppItem.Checked != enabled) _perAppItem.Checked = enabled;
            };
            _perApp.ShowMiniBarChanged += show =>
            {
                if (_miniBarItem.Checked != show) _miniBarItem.Checked = show;
                ApplyMiniBarVisibility(show);
            };
            _perApp.ActiveAppChanged += appName =>
            {
                _miniBar.UpdateState(_hook.Enabled, appName);
            };
            _perApp.ModeChangedWithContext += (enabled, appName) =>
            {
                _miniBar.UpdateState(enabled, appName ?? _perApp.CurrentAppName);
            };
        }

        public void Start()
        {
            _hook.Install();
            _perApp.Start();
            UpdateTrayVisuals(_hook.Enabled);
            _miniBar.UpdateState(_hook.Enabled, _perApp.CurrentAppName);
            ApplyMiniBarVisibility(_perApp.ShowMiniBar);
        }

        private void ApplyMiniBarVisibility(bool show)
        {
            if (show)
            {
                _miniBar.Show();
            }
            else
            {
                _miniBar.Hide();
            }
        }

        private void OnEnabledChanged(bool enabled)
        {
            UpdateTrayVisuals(enabled);
            _miniBar.UpdateState(enabled, _perApp.CurrentAppName);
        }

        private void UpdateTrayVisuals(bool enabled)
        {
            _trayIcon.Icon = enabled ? _iconOn : _iconOff;
            _trayIcon.Text = enabled
                ? "Bamini Live: ON (\u0BA4\u0BAE\u0BBF\u0BB4\u0BCD) — F9 / Ctrl+Shift+B"
                : "Bamini Live: OFF (English) — F9 / Ctrl+Shift+B";
            _toggleItem.Text = enabled
                ? "Bamini Live: ON  (F9 / Ctrl+Shift+B)"
                : "Bamini Live: OFF (F9 / Ctrl+Shift+B)";
        }

        private void ShowMainWindow()
        {
            if (_mainWindow == null)
            {
                _mainWindow = new MainWindow(_hook, _perApp);
            }
            _mainWindow.Show();
            _mainWindow.WindowState = WindowState.Normal;
            _mainWindow.Activate();
        }

        public void Dispose()
        {
            _perApp.Dispose();
            _hook.Dispose();
            _trayIcon.Visible = false;
            _trayIcon.Dispose();
            _miniBar.Close();
            if (_mainWindow != null)
            {
                _mainWindow.Close();
            }
            _iconOn.Dispose();
            _iconOff.Dispose();
        }

        [DllImport("user32.dll", CharSet = CharSet.Auto)]
        private static extern bool DestroyIcon(IntPtr handle);

        private static Icon CreateTrayIcon(string label, Color bg, Color border, Color fg)
        {
            using (var bmp = new Bitmap(32, 32))
            using (var g = Graphics.FromImage(bmp))
            {
                g.SmoothingMode = SmoothingMode.HighQuality;
                g.TextRenderingHint = System.Drawing.Text.TextRenderingHint.AntiAliasGridFit;
                g.Clear(Color.Transparent);

                using (var path = CreateRoundedRect(1.5f, 1.5f, 29f, 29f, 7f))
                using (var brush = new SolidBrush(bg))
                using (var pen = new Pen(border, 2.2f))
                {
                    g.FillPath(brush, path);
                    g.DrawPath(pen, path);
                }

                float fontSize = label.Length > 1 ? 11.5f : 17.5f;
                float yOffset = label.Length > 1 ? 1f : -2.2f;
                using (var font = new Font("Nirmala UI", fontSize, System.Drawing.FontStyle.Bold, GraphicsUnit.Pixel))
                using (var textBrush = new SolidBrush(fg))
                using (var sf = new StringFormat { Alignment = StringAlignment.Center, LineAlignment = StringAlignment.Center })
                {
                    g.DrawString(label, font, textBrush, new RectangleF(0, yOffset, 32, 32), sf);
                }

                IntPtr hIcon = bmp.GetHicon();
                try
                {
                    return (Icon)Icon.FromHandle(hIcon).Clone();
                }
                finally
                {
                    DestroyIcon(hIcon);
                }
            }
        }

        private static GraphicsPath CreateRoundedRect(float x, float y, float w, float h, float r)
        {
            float d = r * 2f;
            var path = new GraphicsPath();
            path.AddArc(x, y, d, d, 180, 90);
            path.AddArc(x + w - d, y, d, d, 270, 90);
            path.AddArc(x + w - d, y + h - d, d, d, 0, 90);
            path.AddArc(x, y + h - d, d, d, 90, 90);
            path.CloseFigure();
            return path;
        }
    }
}
