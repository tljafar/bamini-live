using System;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media;

namespace BaminiLive
{
    /// <summary>
    /// Shared dark-studio WPF theme tokens and reusable component factories (DRY).
    /// </summary>
    public static class UiTheme
    {
        public static readonly SolidColorBrush BgWindow = Brush("#14161C");
        public static readonly SolidColorBrush BgCard = Brush("#1C1F28");
        public static readonly SolidColorBrush BgInput = Brush("#111318");
        public static readonly SolidColorBrush BgElevated = Brush("#252A36");
        public static readonly SolidColorBrush BgHover = Brush("#2F3646");
        public static readonly SolidColorBrush BorderSubtle = Brush("#2D3342");

        public static readonly SolidColorBrush AccentTeal = Brush("#14B89A");
        public static readonly SolidColorBrush AccentTealDark = Brush("#0F8E77");
        public static readonly SolidColorBrush AccentTealTint = Brush("#16332F");
        public static readonly SolidColorBrush AccentBlue = Brush("#3B82F6");
        public static readonly SolidColorBrush AccentBlueDark = Brush("#2563EB");
        public static readonly SolidColorBrush DangerRed = Brush("#DC4C4C");
        public static readonly SolidColorBrush DangerRedDark = Brush("#B83B3B");

        public static readonly SolidColorBrush TextPrimary = Brush("#F1F5F9");
        public static readonly SolidColorBrush TextSecondary = Brush("#94A3B8");
        public static readonly SolidColorBrush TextMuted = Brush("#64748B");
        public static readonly SolidColorBrush TextTeal = Brush("#5EEAD4");

        public static readonly FontFamily UiFont = new FontFamily("Segoe UI");
        public static readonly FontFamily TamilFont = new FontFamily("Nirmala UI");
        public static readonly FontFamily MonoFont = new FontFamily("Consolas");

        public static SolidColorBrush Brush(string hex)
        {
            var b = new SolidColorBrush((Color)ColorConverter.ConvertFromString(hex));
            b.Freeze();
            return b;
        }

        public static Border CreateCard(UIElement child, Thickness? padding = null, double radius = 10)
        {
            return new Border
            {
                Background = BgCard,
                BorderBrush = BorderSubtle,
                BorderThickness = new Thickness(1),
                CornerRadius = new CornerRadius(radius),
                Padding = padding ?? new Thickness(14),
                Child = child
            };
        }

        public static TextBlock CreateSectionLabel(string text)
        {
            return new TextBlock
            {
                Text = text,
                FontFamily = UiFont,
                FontSize = 11.5,
                FontWeight = FontWeights.SemiBold,
                Foreground = TextSecondary,
                Margin = new Thickness(0, 0, 0, 6)
            };
        }

        public static Button CreatePillButton(
            string text,
            SolidColorBrush bg,
            SolidColorBrush hoverBg,
            SolidColorBrush fg = null,
            double radius = 8,
            Thickness? padding = null,
            double fontSize = 12.5)
        {
            var btn = new Button
            {
                Content = text,
                FontFamily = UiFont,
                FontSize = fontSize,
                FontWeight = FontWeights.SemiBold,
                Foreground = fg ?? Brushes.White,
                Background = bg,
                Padding = padding ?? new Thickness(14, 7, 14, 7),
                BorderThickness = new Thickness(0),
                Cursor = Cursors.Hand,
                Focusable = false
            };

            var template = new ControlTemplate(typeof(Button));
            var borderFactory = new FrameworkElementFactory(typeof(Border));
            borderFactory.Name = "bd";
            borderFactory.SetValue(Border.BackgroundProperty, new TemplateBindingExtension(Button.BackgroundProperty));
            borderFactory.SetValue(Border.CornerRadiusProperty, new CornerRadius(radius));
            borderFactory.SetValue(Border.PaddingProperty, new TemplateBindingExtension(Button.PaddingProperty));

            var cpFactory = new FrameworkElementFactory(typeof(ContentPresenter));
            cpFactory.SetValue(ContentPresenter.HorizontalAlignmentProperty, HorizontalAlignment.Center);
            cpFactory.SetValue(ContentPresenter.VerticalAlignmentProperty, VerticalAlignment.Center);
            borderFactory.AppendChild(cpFactory);

            template.VisualTree = borderFactory;

            var hoverTrigger = new Trigger { Property = UIElement.IsMouseOverProperty, Value = true };
            hoverTrigger.Setters.Add(new Setter(Border.BackgroundProperty, hoverBg, "bd"));
            template.Triggers.Add(hoverTrigger);

            btn.Template = template;
            return btn;
        }

        public static TextBox CreateDarkTextBox(bool isReadOnly = false, double fontSize = 13.5, FontFamily font = null, double height = double.NaN)
        {
            var tb = new TextBox
            {
                AcceptsReturn = true,
                TextWrapping = TextWrapping.Wrap,
                VerticalScrollBarVisibility = ScrollBarVisibility.Auto,
                IsReadOnly = isReadOnly,
                FontFamily = font ?? TamilFont,
                FontSize = fontSize,
                Background = BgInput,
                Foreground = isReadOnly ? TextTeal : TextPrimary,
                CaretBrush = AccentTeal,
                BorderBrush = BorderSubtle,
                BorderThickness = new Thickness(1),
                Padding = new Thickness(10, 8, 10, 8)
            };
            if (!double.IsNaN(height)) tb.Height = height;
            return tb;
        }
    }
}
