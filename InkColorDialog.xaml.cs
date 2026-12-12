using System.Globalization;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;

namespace DcInk;

public partial class InkColorDialog : Window
{
    public Color SelectedColor { get; private set; }

    public InkColorDialog(Color current)
    {
        InitializeComponent();
        SourceInitialized += (_, _) => ThemeManager.ApplyWindowBackdrop(this, ThemeManager.IsDarkActive);

        string[] palette =
        [
            "1F242D", "495466", "65748B", "94A3B8", "CBD5E1", "E2E8F0", "F8FAFC", "FFFFFF",
            "991B1B", "C2410C", "A16207", "166534", "0F766E", "1D4ED8", "6D28D9", "9D174D",
            "DC2626", "F97316", "FACC15", "16A34A", "06B6D4", "2563EB", "8B5CF6", "EC4899",
            "FB7185", "FDBA74", "FDE047", "86EFAC", "67E8F9", "93C5FD", "C4B5FD", "F9A8D4",
            "FECDD3", "FED7AA", "FEF08A", "BBF7D0", "A5F3FC", "BFDBFE", "DDD6FE", "FBCFE8"
        ];

        foreach (var code in palette)
        {
            var hex = "#" + code;
            var button = new Button
            {
                Style = (Style)FindResource("ToolbarButtonStyle"),
                Padding = new Thickness(3),
                Margin = new Thickness(0),
                ToolTip = hex,
                Content = new Border
                {
                    Background = new SolidColorBrush((Color)ColorConverter.ConvertFromString(hex)),
                    CornerRadius = new CornerRadius(7), Height = 27, Width = 27,
                    BorderBrush = (Brush)FindResource("BorderSubtleBrush"), BorderThickness = new Thickness(1)
                }
            };
            button.Click += (_, _) => HexInput.Text = hex;
            Palette.Children.Add(button);
        }

        HexInput.Text = $"#{current.R:X2}{current.G:X2}{current.B:X2}";
        Loaded += (_, _) =>
        {
            HexInput.Focus();
            HexInput.SelectAll();
        };
    }

    private void HexInput_TextChanged(object sender, TextChangedEventArgs e)
    {
        var hex = HexInput.Text.Trim();
        if (hex.StartsWith('#')) hex = hex[1..];
        if (hex.Length == 6 && int.TryParse(hex, NumberStyles.AllowHexSpecifier, CultureInfo.InvariantCulture, out var rgb))
        {
            SelectedColor = Color.FromRgb((byte)(rgb >> 16), (byte)(rgb >> 8), (byte)rgb);
            Preview.Background = new SolidColorBrush(SelectedColor);
            Confirm.IsEnabled = true;
            Hint.Foreground = (Brush)FindResource("TextSecondaryBrush");
            Hint.Text = "Chọn một màu ở trên hoặc nhập mã HEX.";
        }
        else
        {
            Confirm.IsEnabled = false;
            Hint.Foreground = (Brush)FindResource("SaveErrorBrush");
            Hint.Text = "Dùng 6 ký tự từ 0–9, A–F, ví dụ #2563EB.";
        }
    }

    private void Confirm_Click(object sender, RoutedEventArgs e) => DialogResult = true;
}
