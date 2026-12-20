using System;
using System.Collections.Generic;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Media.Effects;
using System.Windows.Threading;

namespace BaminiLive
{
    public class MainWindow : Window
    {
        private readonly GlobalBaminiHook _hook;
        private readonly PerAppManager _perApp;

        private readonly Button _btnToggle;
        private readonly Button _btnMiniBar;
        private readonly Button[] _navButtons;
        private readonly UIElement[] _pages;
        private readonly ContentControl _pageHost;

        // Converter controls
        private readonly TextBox _convInput;
        private readonly TextBox _convOutput;
        private readonly TextBlock _lblIn;
        private readonly TextBlock _lblOut;
        private readonly Button _btnDirection;
        private bool _baminiToUnicode = true;

        // Per-App controls
        private readonly CheckBox _chkPerApp;
        private readonly StackPanel _appRowsPanel;

        public MainWindow(GlobalBaminiHook hook, PerAppManager perApp)
        {
            _hook = hook;
            _perApp = perApp;

            Title = "Bamini Live";
            Width = 800;
            Height = 600;
            WindowStartupLocation = WindowStartupLocation.CenterScreen;
            WindowStyle = WindowStyle.None;
            AllowsTransparency = true;
            Background = Brushes.Transparent;
            ResizeMode = ResizeMode.CanMinimize;

            var rootGrid = new Grid();
            rootGrid.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto }); // Header
            rootGrid.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto }); // Segmented nav
            rootGrid.RowDefinitions.Add(new RowDefinition { Height = new GridLength(1, GridUnitType.Star) }); // Content

            // --- HEADER BAR ---
            var header = new DockPanel
            {
                Background = UiTheme.BgCard,
                Margin = new Thickness(0),
                LastChildFill = true
            };
            var headerBorder = new Border
            {
                Background = UiTheme.BgCard,
                BorderBrush = UiTheme.BorderSubtle,
                BorderThickness = new Thickness(0, 0, 0, 1),
                CornerRadius = new CornerRadius(14, 14, 0, 0),
                Padding = new Thickness(18, 12, 14, 12),
                Child = header
            };
            headerBorder.MouseLeftButtonDown += (s, e) =>
            {
                if (e.ButtonState == MouseButtonState.Pressed)
                {
                    try { DragMove(); } catch { }
                }
            };

            // Right-side header actions
            var headerActions = new StackPanel
            {
                Orientation = Orientation.Horizontal,
                VerticalAlignment = VerticalAlignment.Center
            };
            DockPanel.SetDock(headerActions, Dock.Right);

            _btnMiniBar = UiTheme.CreatePillButton(
                "Mini-Bar",
                UiTheme.BgElevated,
                UiTheme.BgHover,
                UiTheme.TextPrimary,
                radius: 8,
                padding: new Thickness(11, 6, 11, 6),
                fontSize: 12);
            _btnMiniBar.Margin = new Thickness(0, 0, 8, 0);
            _btnMiniBar.Click += (s, e) => _perApp.ShowMiniBar = !_perApp.ShowMiniBar;

            _btnToggle = UiTheme.CreatePillButton(
                "\u0BA4\u0BAE\u0BBF\u0BB4\u0BCD  ON",
                UiTheme.AccentTealDark,
                UiTheme.AccentTeal,
                Brushes.White,
                radius: 8,
                padding: new Thickness(14, 6, 14, 6),
                fontSize: 12);
            _btnToggle.Margin = new Thickness(0, 0, 10, 0);
            _btnToggle.Click += (s, e) => _hook.Enabled = !_hook.Enabled;

            var btnMin = UiTheme.CreatePillButton(
                "\u2013",
                Brushes.Transparent,
                UiTheme.BgHover,
                UiTheme.TextSecondary,
                radius: 7,
                padding: new Thickness(9, 4, 9, 4),
                fontSize: 13);
            btnMin.Click += (s, e) => WindowState = WindowState.Minimized;

            var btnClose = UiTheme.CreatePillButton(
                "\u2715",
                Brushes.Transparent,
                UiTheme.DangerRed,
                UiTheme.TextSecondary,
                radius: 7,
                padding: new Thickness(9, 4, 9, 4),
                fontSize: 12);
            btnClose.ToolTip = "Hide to system tray";
            btnClose.Click += (s, e) => Hide();

            headerActions.Children.Add(_btnMiniBar);
            headerActions.Children.Add(_btnToggle);
            headerActions.Children.Add(btnMin);
            headerActions.Children.Add(btnClose);

            // Left-side logo & title
            var brandStack = new StackPanel
            {
                Orientation = Orientation.Horizontal,
                VerticalAlignment = VerticalAlignment.Center
            };
            var logoBadge = new Border
            {
                Width = 34,
                Height = 34,
                CornerRadius = new CornerRadius(9),
                Background = UiTheme.Brush("#0E2A2E"),
                BorderBrush = UiTheme.AccentTeal,
                BorderThickness = new Thickness(1.5),
                Margin = new Thickness(0, 0, 12, 0),
                Child = new TextBlock
                {
                    Text = "\u0BA4",
                    FontFamily = UiTheme.TamilFont,
                    FontSize = 18,
                    FontWeight = FontWeights.Bold,
                    Foreground = UiTheme.TextTeal,
                    HorizontalAlignment = HorizontalAlignment.Center,
                    VerticalAlignment = VerticalAlignment.Center,
                    Margin = new Thickness(0, -3, 0, 0)
                }
            };
            var titleStack = new StackPanel { VerticalAlignment = VerticalAlignment.Center };
            titleStack.Children.Add(new TextBlock
            {
                Text = "Bamini Live",
                FontFamily = UiTheme.UiFont,
                FontSize = 15,
                FontWeight = FontWeights.Bold,
                Foreground = UiTheme.TextPrimary
            });
            titleStack.Children.Add(new TextBlock
            {
                Text = "System-wide Tamil Unicode typer  \u2022  Toggle: F9 or Ctrl+Shift+B",
                FontFamily = UiTheme.UiFont,
                FontSize = 11,
                Foreground = UiTheme.TextMuted
            });
            brandStack.Children.Add(logoBadge);
            brandStack.Children.Add(titleStack);

            header.Children.Add(headerActions);
            header.Children.Add(brandStack);
            Grid.SetRow(headerBorder, 0);
            rootGrid.Children.Add(headerBorder);

            // --- SEGMENTED NAVIGATION ---
            var navPanel = new StackPanel
            {
                Orientation = Orientation.Horizontal,
                Margin = new Thickness(18, 12, 18, 4)
            };
            string[] tabTitles = { "Live & Converter", "Per-App Auto-Toggle", "Bamini Keymap", "Illustrator Setup" };
            _navButtons = new Button[tabTitles.Length];
            for (int i = 0; i < tabTitles.Length; i++)
            {
                int idx = i;
                var nb = UiTheme.CreatePillButton(
                    tabTitles[i],
                    UiTheme.BgCard,
                    UiTheme.BgHover,
                    UiTheme.TextSecondary,
                    radius: 8,
                    padding: new Thickness(14, 7, 14, 7),
                    fontSize: 12);
                nb.Margin = new Thickness(0, 0, 8, 0);
                nb.Click += (s, e) => SelectPage(idx);
                _navButtons[i] = nb;
                navPanel.Children.Add(nb);
            }
            Grid.SetRow(navPanel, 1);
            rootGrid.Children.Add(navPanel);

            // --- PAGES ---
            var pageConverter = BuildConverterPage(out _convInput, out _convOutput, out _lblIn, out _lblOut, out _btnDirection);
            var pagePerApp = BuildPerAppPage(out _chkPerApp, out _appRowsPanel);
            var pageKeymap = BuildKeymapPage();
            var pageIllustrator = BuildIllustratorPage();

            _pages = new UIElement[] { pageConverter, pagePerApp, pageKeymap, pageIllustrator };
            _pageHost = new ContentControl { Margin = new Thickness(18, 8, 18, 18) };
            Grid.SetRow(_pageHost, 2);
            rootGrid.Children.Add(_pageHost);

            var shell = new Border
            {
                Background = UiTheme.BgWindow,
                BorderBrush = UiTheme.BorderSubtle,
                BorderThickness = new Thickness(1),
                CornerRadius = new CornerRadius(14),
                Margin = new Thickness(12),
                Child = rootGrid,
                Effect = new DropShadowEffect
                {
                    Color = Colors.Black,
                    BlurRadius = 22,
                    ShadowDepth = 4,
                    Opacity = 0.65
                }
            };

            Content = shell;

            ApplyConverterDirectionUi();
            RunConverter();
            SelectPage(0);

            _hook.EnabledChanged += OnHookEnabledChanged;
            _perApp.PerAppEnabledChanged += OnPerAppEnabledChanged;
            _perApp.ShowMiniBarChanged += OnShowMiniBarChanged;
            _perApp.AppStatesChanged += OnAppStatesChanged;

            UpdateToggleUi(_hook.Enabled);
            UpdateMiniBarButtonUi(_perApp.ShowMiniBar);
            RefreshAppRows();

            Closing += (s, e) =>
            {
                e.Cancel = true;
                Hide();
            };
        }

        private void SelectPage(int index)
        {
            _pageHost.Content = _pages[index];
            for (int i = 0; i < _navButtons.Length; i++)
            {
                bool active = (i == index);
                _navButtons[i].Background = active ? UiTheme.AccentTealTint : UiTheme.BgCard;
                _navButtons[i].Foreground = active ? UiTheme.TextTeal : UiTheme.TextSecondary;
            }
        }

        private UIElement BuildConverterPage(
            out TextBox convInput, out TextBox convOutput,
            out TextBlock lblIn, out TextBlock lblOut, out Button btnDirection)
        {
            var stack = new StackPanel();

            // Live Typing Card
            var liveInner = new StackPanel();
            liveInner.Children.Add(UiTheme.CreateSectionLabel("LIVE TYPING PLAYGROUND  (Type in Bamini with F9 ON)"));
            var liveBox = UiTheme.CreateDarkTextBox(false, 14, UiTheme.TamilFont, 76);
            liveInner.Children.Add(liveBox);
            var liveCard = UiTheme.CreateCard(liveInner, new Thickness(14, 12, 14, 12));
            liveCard.Margin = new Thickness(0, 0, 0, 12);
            stack.Children.Add(liveCard);

            // Two-Way Converter Card
            var convInner = new StackPanel();

            var inRow = new DockPanel { Margin = new Thickness(0, 0, 0, 6) };
            btnDirection = UiTheme.CreatePillButton(
                "\u21C4  Bamini -> Unicode",
                UiTheme.AccentBlueDark,
                UiTheme.AccentBlue,
                Brushes.White,
                radius: 7,
                padding: new Thickness(12, 5, 12, 5),
                fontSize: 11.5);
            DockPanel.SetDock(btnDirection, Dock.Right);
            btnDirection.Click += (s, e) => SwapConverterDirection();

            lblIn = UiTheme.CreateSectionLabel("INPUT — LEGACY BAMINI");
            lblIn.VerticalAlignment = VerticalAlignment.Center;
            lblIn.Margin = new Thickness(0);

            inRow.Children.Add(btnDirection);
            inRow.Children.Add(lblIn);
            convInner.Children.Add(inRow);

            convInput = UiTheme.CreateDarkTextBox(false, 12.5, UiTheme.MonoFont, 92);
            convInput.Text = "tzf;fk;! nfhOk;G - jkpo; fzpdp";
            convInput.TextChanged += (s, e) => RunConverter();
            convInner.Children.Add(convInput);

            var outRow = new DockPanel { Margin = new Thickness(0, 12, 0, 6) };
            var btnCopy = UiTheme.CreatePillButton(
                "Copy Output",
                UiTheme.AccentTealDark,
                UiTheme.AccentTeal,
                Brushes.White,
                radius: 7,
                padding: new Thickness(12, 5, 12, 5),
                fontSize: 11.5);
            DockPanel.SetDock(btnCopy, Dock.Right);

            lblOut = UiTheme.CreateSectionLabel("OUTPUT — TAMIL UNICODE");
            lblOut.VerticalAlignment = VerticalAlignment.Center;
            lblOut.Margin = new Thickness(0);

            outRow.Children.Add(btnCopy);
            outRow.Children.Add(lblOut);
            convInner.Children.Add(outRow);

            var outBox = UiTheme.CreateDarkTextBox(true, 14, UiTheme.TamilFont, 108);
            convOutput = outBox;
            convInner.Children.Add(outBox);

            btnCopy.Click += (s, e) =>
            {
                if (!string.IsNullOrEmpty(outBox.Text))
                {
                    Clipboard.SetText(outBox.Text);
                    btnCopy.Content = "Copied!";
                    var timer = new DispatcherTimer { Interval = TimeSpan.FromMilliseconds(1200) };
                    timer.Tick += (ts, te) => { btnCopy.Content = "Copy Output"; timer.Stop(); };
                    timer.Start();
                }
            };

            stack.Children.Add(UiTheme.CreateCard(convInner, new Thickness(14, 12, 14, 14)));
            return new ScrollViewer { VerticalScrollBarVisibility = ScrollBarVisibility.Auto, Content = stack };
        }

        private UIElement BuildPerAppPage(out CheckBox chkPerApp, out StackPanel rowsPanel)
        {
            var root = new Grid();
            root.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto });
            root.RowDefinitions.Add(new RowDefinition { Height = new GridLength(1, GridUnitType.Star) });

            var topStack = new StackPanel();
            chkPerApp = new CheckBox
            {
                Content = "Enable Per-App Auto-Toggle",
                IsChecked = _perApp.PerAppEnabled,
                FontFamily = UiTheme.UiFont,
                FontSize = 13.5,
                FontWeight = FontWeights.SemiBold,
                Foreground = UiTheme.TextTeal,
                Cursor = Cursors.Hand
            };
            var localChk = chkPerApp;
            chkPerApp.Checked += (s, e) => _perApp.PerAppEnabled = true;
            chkPerApp.Unchecked += (s, e) => _perApp.PerAppEnabled = false;

            topStack.Children.Add(chkPerApp);
            topStack.Children.Add(new TextBlock
            {
                Text = "Press F9 / Ctrl+Shift+B inside any app (e.g. Adobe Illustrator) to save Tamil ON for that app. Switching to other apps automatically restores their remembered state (default: English).",
                FontFamily = UiTheme.UiFont,
                FontSize = 12,
                Foreground = UiTheme.TextSecondary,
                TextWrapping = TextWrapping.Wrap,
                Margin = new Thickness(0, 6, 0, 12)
            });

            var chkStartup = new CheckBox
            {
                Content = "Start Bamini Live automatically when Windows starts",
                IsChecked = StartupManager.IsEnabled(),
                FontFamily = UiTheme.UiFont,
                FontSize = 13,
                FontWeight = FontWeights.SemiBold,
                Foreground = UiTheme.TextPrimary,
                Cursor = Cursors.Hand
            };
            chkStartup.Checked += (s, e) => StartupManager.SetEnabled(true);
            chkStartup.Unchecked += (s, e) => StartupManager.SetEnabled(false);
            topStack.Children.Add(chkStartup);

            var topCard = UiTheme.CreateCard(topStack);
            topCard.Margin = new Thickness(0, 0, 0, 12);
            Grid.SetRow(topCard, 0);
            root.Children.Add(topCard);

            // Remembered apps list card
            var listGrid = new Grid();
            listGrid.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto });
            listGrid.RowDefinitions.Add(new RowDefinition { Height = new GridLength(1, GridUnitType.Star) });

            var headerRow = new DockPanel { Margin = new Thickness(0, 0, 0, 10) };
            var btnClear = UiTheme.CreatePillButton(
                "Clear List",
                UiTheme.DangerRedDark,
                UiTheme.DangerRed,
                Brushes.White,
                radius: 7,
                padding: new Thickness(12, 5, 12, 5),
                fontSize: 11.5);
            DockPanel.SetDock(btnClear, Dock.Right);
            btnClear.Click += (s, e) => _perApp.ClearRememberedApps();

            var lblList = UiTheme.CreateSectionLabel("REMEMBERED APPLICATIONS");
            lblList.VerticalAlignment = VerticalAlignment.Center;
            lblList.Margin = new Thickness(0);

            headerRow.Children.Add(btnClear);
            headerRow.Children.Add(lblList);
            Grid.SetRow(headerRow, 0);
            listGrid.Children.Add(headerRow);

            rowsPanel = new StackPanel();
            var scroller = new ScrollViewer
            {
                VerticalScrollBarVisibility = ScrollBarVisibility.Auto,
                Content = rowsPanel
            };
            Grid.SetRow(scroller, 1);
            listGrid.Children.Add(scroller);

            var listCard = UiTheme.CreateCard(listGrid);
            Grid.SetRow(listCard, 1);
            root.Children.Add(listCard);

            return root;
        }

        private UIElement BuildKeymapPage()
        {
            var stack = new StackPanel();

            stack.Children.Add(CreateKeymapSection("1. VOWELS (\u0B89\u0BAF\u0BBF\u0BB0\u0BCD)",
                "m = \u0B85    M = \u0B86    , = \u0B87    < = \u0B88    c = \u0B89    C = \u0B8A\n" +
                "v = \u0B8E    V = \u0B8F    I = \u0B90    x = \u0B92    X = \u0B93    xs = \u0B94    / = \u0B83"));

            stack.Children.Add(CreateKeymapSection("2. CONSONANTS (\u0BAE\u0BC6\u0BAF\u0BCD / \u0B89\u0BAF\u0BBF\u0BB0\u0BCD\u0BAE\u0BC6\u0BAF\u0BCD)",
                "f = \u0B95    q = \u0B99    r = \u0B9A    Q = \u0B9E    l = \u0B9F    z = \u0BA3\n" +
                "j = \u0BA4    e = \u0BA8    g = \u0BAA    k = \u0BAE    a = \u0BAF    u = \u0BB0\n" +
                "y = \u0BB2    t = \u0BB5    o = \u0BB4    s = \u0BB3    w = \u0BB1    d = \u0BA9\n" +
                "[ = \u0B9C    \\ = \u0BB7    ] = \u0BB8    ` = \u0BB9    = = \u0BB8\u0BCD\u0BB0\u0BC0    { or f;\\ = \u0B95\u0BCD\u0BB7"));

            stack.Children.Add(CreateKeymapSection("3. VOWEL SIGNS (\u0B95\u0BC1\u0BB1\u0BBF\u0BAF\u0BC0\u0B9F\u0BC1\u0B95\u0BB3\u0BCD)",
                "; = \u0BCD (Pulli)    h = \u0BBE    p = \u0BBF    P = \u0BC0    b = \u0B9F\u0BBF    B = \u0B9F\u0BC0\n" +
                "n + c = \u0BC6 (nf = \u0B95\u0BC6)     n + c + h = \u0BCA (nfh = \u0B95\u0BCA)     n + c + s = \u0BCC (nfs = \u0B95\u0BCC)\n" +
                "N + c = \u0BC7 (Nf = \u0B95\u0BC7)     N + c + h = \u0BCB (Nfh = \u0B95\u0BCB)     i + c = \u0BC8 (if = \u0B95\u0BC8)"));

            stack.Children.Add(CreateKeymapSection("4. \u0B89 & \u0B8A FORMS",
                "F=\u0B95\u0BC1   R=\u0B9A\u0BC1   L=\u0B9F\u0BC1   Z=\u0BA3\u0BC1   J=\u0BA4\u0BC1   E=\u0BA8\u0BC1   G=\u0BAA\u0BC1   K=\u0BAE\u0BC1\n" +
                "A=\u0BAF\u0BC1   U=\u0BB0\u0BC1   Y=\u0BB2\u0BC1   T=\u0BB5\u0BC1   O=\u0BB4\u0BC1   S=\u0BB3\u0BC1   W=\u0BB1\u0BC1   D=\u0BA9\u0BC1\n" +
                "Add '+' or '}' after ANY \u0B89-form to upgrade to \u0B8A (G+ = \u0BAA\u0BC2, J} = \u0BA4\u0BC2, K+ = \u0BAE\u0BC2)\n" +
                "Direct \u0B8A keys:   $ = \u0B95\u0BC2    # = \u0B9A\u0BC2    ^ = \u0B9F\u0BC2    % = \u0BAE\u0BC2    & = \u0BB0\u0BC2    * = \u0BB4\u0BC2"));

            return new ScrollViewer { VerticalScrollBarVisibility = ScrollBarVisibility.Auto, Content = stack };
        }

        private static Border CreateKeymapSection(string title, string body)
        {
            var inner = new StackPanel();
            inner.Children.Add(UiTheme.CreateSectionLabel(title));
            inner.Children.Add(new TextBlock
            {
                Text = body,
                FontFamily = UiTheme.TamilFont,
                FontSize = 13,
                Foreground = UiTheme.TextPrimary,
                LineHeight = 22
            });
            var card = UiTheme.CreateCard(inner, new Thickness(14, 11, 14, 11));
            card.Margin = new Thickness(0, 0, 0, 10);
            return card;
        }

        private UIElement BuildIllustratorPage()
        {
            var stack = new StackPanel();
            stack.Children.Add(CreateStepCard("1", "Enable Indic Options (One-Time Setup)",
                "Open Adobe Illustrator -> Edit -> Preferences -> Type... -> check [x] Show Indic Options -> click OK and restart Illustrator."));
            stack.Children.Add(CreateStepCard("2", "Select Middle Eastern & South Asian Composer",
                "Open the Paragraph panel (Window -> Type -> Paragraph, or Ctrl+Alt+T) -> click the top-right panel menu -> select Middle Eastern & South Asian Single-Line Composer (or Every-Line Composer)."));
            stack.Children.Add(CreateStepCard("3", "Type Live on the Artboard",
                "Pick any Tamil Unicode font (Noto Sans Tamil, Nirmala UI, Latha, Anek Tamil), press F9 (or click the Floating Mini-Bar), and type with the Type Tool (T). With Per-App Auto-Toggle ON, Illustrator stays in Tamil while other apps stay in English."));
            return new ScrollViewer { VerticalScrollBarVisibility = ScrollBarVisibility.Auto, Content = stack };
        }

        private static Border CreateStepCard(string num, string title, string description)
        {
            var row = new DockPanel();
            var badge = new Border
            {
                Width = 30,
                Height = 30,
                CornerRadius = new CornerRadius(15),
                Background = UiTheme.AccentTealTint,
                BorderBrush = UiTheme.AccentTealDark,
                BorderThickness = new Thickness(1),
                Margin = new Thickness(0, 0, 14, 0),
                VerticalAlignment = VerticalAlignment.Top,
                Child = new TextBlock
                {
                    Text = num,
                    FontFamily = UiTheme.UiFont,
                    FontSize = 13,
                    FontWeight = FontWeights.Bold,
                    Foreground = UiTheme.TextTeal,
                    HorizontalAlignment = HorizontalAlignment.Center,
                    VerticalAlignment = VerticalAlignment.Center
                }
            };
            DockPanel.SetDock(badge, Dock.Left);

            var textStack = new StackPanel();
            textStack.Children.Add(new TextBlock
            {
                Text = title,
                FontFamily = UiTheme.UiFont,
                FontSize = 13.5,
                FontWeight = FontWeights.SemiBold,
                Foreground = UiTheme.TextPrimary,
                Margin = new Thickness(0, 0, 0, 4)
            });
            textStack.Children.Add(new TextBlock
            {
                Text = description,
                FontFamily = UiTheme.UiFont,
                FontSize = 12.5,
                Foreground = UiTheme.TextSecondary,
                TextWrapping = TextWrapping.Wrap,
                LineHeight = 19
            });

            row.Children.Add(badge);
            row.Children.Add(textStack);

            var card = UiTheme.CreateCard(row);
            card.Margin = new Thickness(0, 0, 0, 10);
            return card;
        }

        private void SwapConverterDirection()
        {
            string currentOut = _convOutput.Text;
            _baminiToUnicode = !_baminiToUnicode;
            ApplyConverterDirectionUi();
            _convInput.Text = currentOut;
            RunConverter();
        }

        private void ApplyConverterDirectionUi()
        {
            if (_baminiToUnicode)
            {
                _lblIn.Text = "INPUT \u2014 LEGACY BAMINI";
                _lblOut.Text = "OUTPUT \u2014 TAMIL UNICODE";
                _btnDirection.Content = "\u21C4  Bamini -> Unicode";
                _convInput.FontFamily = UiTheme.MonoFont;
                _convInput.FontSize = 12.5;
                _convOutput.FontFamily = UiTheme.TamilFont;
                _convOutput.FontSize = 14;
            }
            else
            {
                _lblIn.Text = "INPUT \u2014 TAMIL UNICODE";
                _lblOut.Text = "OUTPUT \u2014 LEGACY BAMINI";
                _btnDirection.Content = "\u21C4  Unicode -> Bamini";
                _convInput.FontFamily = UiTheme.TamilFont;
                _convInput.FontSize = 14;
                _convOutput.FontFamily = UiTheme.MonoFont;
                _convOutput.FontSize = 12.5;
            }
        }

        private void RunConverter()
        {
            _convOutput.Text = _baminiToUnicode
                ? BaminiEngine.ConvertString(_convInput.Text)
                : BaminiEngine.ConvertUnicodeToBamini(_convInput.Text);
        }

        private void OnHookEnabledChanged(bool enabled)
        {
            Dispatcher.BeginInvoke(new Action<bool>(UpdateToggleUi), enabled);
        }

        private void OnPerAppEnabledChanged(bool enabled)
        {
            Dispatcher.BeginInvoke(new Action(() =>
            {
                if (_chkPerApp.IsChecked != enabled) _chkPerApp.IsChecked = enabled;
            }));
        }

        private void OnShowMiniBarChanged(bool show)
        {
            Dispatcher.BeginInvoke(new Action<bool>(UpdateMiniBarButtonUi), show);
        }

        private void OnAppStatesChanged()
        {
            Dispatcher.BeginInvoke(new Action(RefreshAppRows));
        }

        private void UpdateToggleUi(bool enabled)
        {
            if (enabled)
            {
                _btnToggle.Content = "\u25CF  \u0BA4\u0BAE\u0BBF\u0BB4\u0BCD  ON";
                _btnToggle.Background = UiTheme.AccentTealDark;
            }
            else
            {
                _btnToggle.Content = "\u25CB  EN  OFF";
                _btnToggle.Background = UiTheme.BgElevated;
            }
        }

        private void UpdateMiniBarButtonUi(bool show)
        {
            _btnMiniBar.Content = show ? "Mini-Bar: ON" : "Mini-Bar: OFF";
            _btnMiniBar.Foreground = show ? UiTheme.TextTeal : UiTheme.TextSecondary;
        }

        private void RefreshAppRows()
        {
            _appRowsPanel.Children.Clear();
            var states = _perApp.GetAppStatesSnapshot();

            if (states.Count == 0)
            {
                _appRowsPanel.Children.Add(new TextBlock
                {
                    Text = "No apps remembered yet \u2014 press F9 inside any app (like Adobe Illustrator) to save its mode.",
                    FontFamily = UiTheme.UiFont,
                    FontSize = 12.5,
                    Foreground = UiTheme.TextMuted,
                    Margin = new Thickness(4, 8, 4, 8)
                });
                return;
            }

            foreach (var kv in states)
            {
                var row = new DockPanel();
                var badge = new Border
                {
                    CornerRadius = new CornerRadius(10),
                    Padding = new Thickness(10, 3, 10, 3),
                    Background = kv.Value ? UiTheme.AccentTealTint : UiTheme.BgElevated,
                    Child = new TextBlock
                    {
                        Text = kv.Value ? "\u0BA4\u0BAE\u0BBF\u0BB4\u0BCD  ON" : "EN  OFF",
                        FontFamily = UiTheme.TamilFont,
                        FontSize = 11.5,
                        FontWeight = FontWeights.SemiBold,
                        Foreground = kv.Value ? UiTheme.TextTeal : UiTheme.TextSecondary
                    }
                };
                DockPanel.SetDock(badge, Dock.Right);

                row.Children.Add(badge);
                row.Children.Add(new TextBlock
                {
                    Text = kv.Key,
                    FontFamily = UiTheme.UiFont,
                    FontSize = 13,
                    Foreground = UiTheme.TextPrimary,
                    VerticalAlignment = VerticalAlignment.Center
                });

                var itemBorder = new Border
                {
                    Background = UiTheme.BgInput,
                    BorderBrush = UiTheme.BorderSubtle,
                    BorderThickness = new Thickness(1),
                    CornerRadius = new CornerRadius(8),
                    Padding = new Thickness(12, 8, 12, 8),
                    Margin = new Thickness(0, 0, 0, 6),
                    Child = row
                };
                _appRowsPanel.Children.Add(itemBorder);
            }
        }
    }
}
