using System;
using System.Runtime.InteropServices;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Interop;
using System.Windows.Media;
using System.Windows.Media.Effects;
using System.Windows.Shapes;

namespace BaminiLive
{
    /// <summary>
    /// Sleek, draggable, non-focus-stealing floating mini-bar pill.
    /// Uses WS_EX_NOACTIVATE so clicking or dragging never steals focus from Adobe Illustrator's Type Tool.
    /// </summary>
    public class FloatingMiniBar : Window
    {
        private const int GWL_EXSTYLE = -20;
        private const int WS_EX_NOACTIVATE = 0x08000000;
        private const int WS_EX_TOOLWINDOW = 0x00000080;

        private readonly Border _pillBorder;
        private readonly Ellipse _statusDot;
        private readonly TextBlock _modeText;
        private readonly TextBlock _appText;

        public event Action ToggleRequested;
        public event Action OpenMainRequested;
        public event Action HideRequested;
        public event Action<double, double> PositionChanged;

        private readonly double _initialX;
        private readonly double _initialY;

        public FloatingMiniBar(double initialX = double.NaN, double initialY = double.NaN)
        {
            _initialX = initialX;
            _initialY = initialY;
            WindowStyle = WindowStyle.None;
            AllowsTransparency = true;
            Background = Brushes.Transparent;
            Topmost = true;
            ShowInTaskbar = false;
            ShowActivated = false;
            ResizeMode = ResizeMode.NoResize;
            SizeToContent = SizeToContent.WidthAndHeight;

            _statusDot = new Ellipse
            {
                Width = 9,
                Height = 9,
                Margin = new Thickness(0, 0, 7, 0),
                VerticalAlignment = VerticalAlignment.Center
            };

            _modeText = new TextBlock
            {
                Text = "\u0BA4\u0BAE\u0BBF\u0BB4\u0BCD",
                FontFamily = UiTheme.TamilFont,
                FontSize = 13,
                FontWeight = FontWeights.Bold,
                Foreground = UiTheme.TextPrimary,
                VerticalAlignment = VerticalAlignment.Center
            };

            // Clickable mode badge
            var modeBadge = new Border
            {
                CornerRadius = new CornerRadius(12),
                Padding = new Thickness(10, 4, 10, 4),
                Background = UiTheme.AccentTealTint,
                Cursor = Cursors.Hand,
                ToolTip = "Click to toggle Bamini Live (F9 / Ctrl+Shift+B)"
            };
            var modeStack = new StackPanel { Orientation = Orientation.Horizontal };
            modeStack.Children.Add(_statusDot);
            modeStack.Children.Add(_modeText);
            modeBadge.Child = modeStack;
            modeBadge.MouseLeftButtonDown += (s, e) =>
            {
                e.Handled = true;
                var h = ToggleRequested;
                if (h != null) h();
            };

            var sep1 = CreateDivider();

            _appText = new TextBlock
            {
                Text = "Ready",
                FontFamily = UiTheme.UiFont,
                FontSize = 11.5,
                Foreground = UiTheme.TextSecondary,
                VerticalAlignment = VerticalAlignment.Center,
                MaxWidth = 110,
                TextTrimming = TextTrimming.CharacterEllipsis,
                Margin = new Thickness(2, 0, 2, 0)
            };

            var sep2 = CreateDivider();

            var btnOpen = UiTheme.CreatePillButton(
                "\u21C4", // ⇄
                Brushes.Transparent,
                UiTheme.BgHover,
                UiTheme.TextPrimary,
                radius: 10,
                padding: new Thickness(7, 3, 7, 3),
                fontSize: 13);
            btnOpen.ToolTip = "Open Converter, Per-App & Keymap";
            btnOpen.PreviewMouseLeftButtonDown += (s, e) =>
            {
                e.Handled = true;
                var h = OpenMainRequested;
                if (h != null) h();
            };

            var btnHide = UiTheme.CreatePillButton(
                "\u2715", // ✕
                Brushes.Transparent,
                UiTheme.BgHover,
                UiTheme.TextMuted,
                radius: 10,
                padding: new Thickness(6, 3, 6, 3),
                fontSize: 11);
            btnHide.ToolTip = "Hide Mini-Bar (re-open from system tray)";
            btnHide.PreviewMouseLeftButtonDown += (s, e) =>
            {
                e.Handled = true;
                var h = HideRequested;
                if (h != null) h();
            };

            var row = new StackPanel
            {
                Orientation = Orientation.Horizontal,
                VerticalAlignment = VerticalAlignment.Center
            };
            row.Children.Add(modeBadge);
            row.Children.Add(sep1);
            row.Children.Add(_appText);
            row.Children.Add(sep2);
            row.Children.Add(btnOpen);
            row.Children.Add(btnHide);

            _pillBorder = new Border
            {
                Background = UiTheme.Brush("#EB181B24"),
                BorderBrush = UiTheme.AccentTealDark,
                BorderThickness = new Thickness(1.2),
                CornerRadius = new CornerRadius(19),
                Padding = new Thickness(6, 5, 6, 5),
                Margin = new Thickness(10),
                Cursor = Cursors.SizeAll,
                Child = row,
                Effect = new DropShadowEffect
                {
                    Color = Colors.Black,
                    BlurRadius = 14,
                    ShadowDepth = 3,
                    Opacity = 0.55
                }
            };

            // Drag anywhere on the pill to move it
            _pillBorder.MouseLeftButtonDown += (s, e) =>
            {
                if (e.ButtonState == MouseButtonState.Pressed)
                {
                    try
                    {
                        DragMove();
                        var posHandler = PositionChanged;
                        if (posHandler != null) posHandler(Left, Top);
                    }
                    catch { }
                }
            };

            Content = _pillBorder;
            SourceInitialized += OnSourceInitialized;
            Loaded += (s, e) => ApplyInitialPosition();

            UpdateState(true, null);
        }

        public void UpdateState(bool enabled, string appName)
        {
            if (!Dispatcher.CheckAccess())
            {
                Dispatcher.BeginInvoke(new Action<bool, string>(UpdateState), enabled, appName);
                return;
            }

            _statusDot.Fill = enabled ? UiTheme.AccentTeal : UiTheme.TextMuted;
            _modeText.Text = enabled ? "\u0BA4\u0BAE\u0BBF\u0BB4\u0BCD" : "EN";
            _modeText.Foreground = enabled ? UiTheme.TextTeal : UiTheme.TextSecondary;
            _pillBorder.BorderBrush = enabled ? UiTheme.AccentTealDark : UiTheme.BorderSubtle;

            if (!string.IsNullOrEmpty(appName))
            {
                _appText.Text = appName;
            }
            else
            {
                _appText.Text = enabled ? "Bamini Live" : "English";
            }
        }

        private void ApplyInitialPosition()
        {
            if (!double.IsNaN(_initialX) && !double.IsNaN(_initialY))
            {
                double vLeft = SystemParameters.VirtualScreenLeft;
                double vTop = SystemParameters.VirtualScreenTop;
                double vRight = vLeft + SystemParameters.VirtualScreenWidth;
                double vBottom = vTop + SystemParameters.VirtualScreenHeight;

                if (_initialX >= vLeft - 20 && _initialX <= vRight - 40 &&
                    _initialY >= vTop - 20 && _initialY <= vBottom - 40)
                {
                    Left = _initialX;
                    Top = _initialY;
                    return;
                }
            }

            PositionBottomRight();
        }

        private void PositionBottomRight()
        {
            var work = SystemParameters.WorkArea;
            Left = work.Right - ActualWidth - 10;
            Top = work.Bottom - ActualHeight - 10;
        }

        private void OnSourceInitialized(object sender, EventArgs e)
        {
            var hwnd = new WindowInteropHelper(this).Handle;
            int exStyle = GetWindowLong(hwnd, GWL_EXSTYLE);
            SetWindowLong(hwnd, GWL_EXSTYLE, exStyle | WS_EX_NOACTIVATE | WS_EX_TOOLWINDOW);
        }

        private static Border CreateDivider()
        {
            return new Border
            {
                Width = 1,
                Height = 16,
                Background = UiTheme.BorderSubtle,
                Margin = new Thickness(7, 0, 7, 0),
                VerticalAlignment = VerticalAlignment.Center
            };
        }

        [DllImport("user32.dll")]
        private static extern int GetWindowLong(IntPtr hwnd, int index);

        [DllImport("user32.dll")]
        private static extern int SetWindowLong(IntPtr hwnd, int index, int newStyle);
    }
}
