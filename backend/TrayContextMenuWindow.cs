using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Interop;
using System.Windows.Media;
using LiquidBattery.Bridge;
using Forms = System.Windows.Forms;

namespace LiquidBattery;

/// <summary>
/// Native WPF + Windows 11 DWM rounded-corner Acrylic context menu for the system tray icon,
/// replacing the legacy rectangular WinForms ContextMenuStrip.
/// </summary>
public sealed class TrayContextMenuWindow : Window
{
    private readonly AppSettings _settings;
    private readonly Action _onOpenPopup;
    private readonly Action _onRefresh;
    private readonly Action _onToggleImages;
    private readonly Action _onToggleAutoStart;
    private readonly Action _onQuit;

    public TrayContextMenuWindow(
        AppSettings settings,
        Action onOpenPopup,
        Action onRefresh,
        Action onToggleImages,
        Action onToggleAutoStart,
        Action onQuit)
    {
        _settings = settings;
        _onOpenPopup = onOpenPopup;
        _onRefresh = onRefresh;
        _onToggleImages = onToggleImages;
        _onToggleAutoStart = onToggleAutoStart;
        _onQuit = onQuit;

        Width = 198;
        SizeToContent = SizeToContent.Height;

        bool isDark = _settings.EffectiveDarkMode();
        Win11DwmHelper.ConfigureFramelessAcrylicFlyout(this, isDark);

        Content = BuildMenuTree(isDark);

        SourceInitialized += (_, _) =>
        {
            var hwnd = new WindowInteropHelper(this).Handle;
            Win11DwmHelper.ApplyHwndAcrylicAndRoundCorners(hwnd, isDark);
        };

        Deactivated += (_, _) => SafeClose();
        PreviewKeyDown += (_, e) =>
        {
            if (e.Key == Key.Escape) SafeClose();
        };
    }

    public void ShowNearCursor()
    {
        var cursor = Forms.Cursor.Position;
        var screen = Forms.Screen.FromPoint(cursor);
        var work = screen.WorkingArea;

        // Measure desired height before positioning
        Measure(new System.Windows.Size(Width, double.PositiveInfinity));
        double menuH = DesiredSize.Height > 10 ? DesiredSize.Height : 176;

        var dpi = VisualTreeHelper.GetDpi(this);
        double sx = dpi.DpiScaleX;
        double sy = dpi.DpiScaleY;

        double cursorDipX = cursor.X / sx;
        double cursorDipY = cursor.Y / sy;
        double workRightDip = work.Right / sx;
        double workBottomDip = work.Bottom / sy;
        double workLeftDip = work.Left / sx;
        double workTopDip = work.Top / sy;

        double left = Math.Clamp(cursorDipX - Width + 24, workLeftDip + 6, workRightDip - Width - 6);
        double top = Math.Clamp(cursorDipY - menuH - 8, workTopDip + 6, workBottomDip - menuH - 6);

        Left = left;
        Top = top;
        Show();
        Activate();
    }

    private UIElement BuildMenuTree(bool isDark)
    {
        var textPrimary = new SolidColorBrush(isDark
            ? System.Windows.Media.Color.FromArgb(245, 255, 255, 255)
            : System.Windows.Media.Color.FromArgb(240, 22, 26, 36));
        var textDanger = new SolidColorBrush(isDark
            ? System.Windows.Media.Color.FromRgb(255, 69, 58)
            : System.Windows.Media.Color.FromRgb(215, 0, 21));
        var hoverBrush = new SolidColorBrush(isDark
            ? System.Windows.Media.Color.FromArgb(36, 255, 255, 255)
            : System.Windows.Media.Color.FromArgb(22, 15, 23, 42));
        var sepBrush = new SolidColorBrush(isDark
            ? System.Windows.Media.Color.FromArgb(28, 255, 255, 255)
            : System.Windows.Media.Color.FromArgb(24, 15, 23, 42));
        var outerTint = new SolidColorBrush(isDark
            ? System.Windows.Media.Color.FromArgb(120, 24, 26, 34)
            : System.Windows.Media.Color.FromArgb(145, 250, 252, 255));
        var borderTint = new SolidColorBrush(isDark
            ? System.Windows.Media.Color.FromArgb(46, 255, 255, 255)
            : System.Windows.Media.Color.FromArgb(180, 255, 255, 255));

        var stack = new StackPanel { Margin = new Thickness(6) };

        stack.Children.Add(MakeRow("显示电量面板", null, textPrimary, hoverBrush, () => _onOpenPopup()));
        stack.Children.Add(MakeRow("立即刷新外设", null, textPrimary, hoverBrush, () => _onRefresh()));
        stack.Children.Add(MakeSeparator(sepBrush));
        stack.Children.Add(MakeRow("真实设备图片", _settings.UseRealDeviceImages, textPrimary, hoverBrush, () => _onToggleImages()));
        stack.Children.Add(MakeRow("开机自动启动", _settings.AutoStart, textPrimary, hoverBrush, () => _onToggleAutoStart()));
        stack.Children.Add(MakeSeparator(sepBrush));
        stack.Children.Add(MakeRow("退出 LiquidBattery", null, textDanger, hoverBrush, () => _onQuit(), isBold: true));

        return new Border
        {
            Background = outerTint,
            BorderBrush = borderTint,
            BorderThickness = new Thickness(1),
            CornerRadius = new CornerRadius(8),
            Child = stack
        };
    }

    private Border MakeRow(
        string label,
        bool? isChecked,
        System.Windows.Media.Brush fg,
        System.Windows.Media.Brush hoverBg,
        Action onClick,
        bool isBold = false)
    {
        var rowBorder = new Border
        {
            CornerRadius = new CornerRadius(7),
            Padding = new Thickness(10, 7, 10, 7),
            Background = System.Windows.Media.Brushes.Transparent,
            Cursor = System.Windows.Input.Cursors.Hand
        };

        var grid = new Grid();
        grid.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
        grid.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });

        var txt = new TextBlock
        {
            Text = label,
            Foreground = fg,
            FontSize = 12.5,
            FontFamily = new System.Windows.Media.FontFamily("Segoe UI Variable Text, Microsoft YaHei UI"),
            FontWeight = isBold ? FontWeights.SemiBold : FontWeights.Normal,
            VerticalAlignment = VerticalAlignment.Center
        };
        Grid.SetColumn(txt, 0);
        grid.Children.Add(txt);

        if (isChecked.HasValue)
        {
            var accent = Win11DwmHelper.ParseHexColor(_settings.AccentColor, System.Windows.Media.Color.FromRgb(48, 209, 88));
            var badge = new Border
            {
                Width = 18,
                Height = 18,
                CornerRadius = new CornerRadius(9),
                Background = isChecked.Value
                    ? new SolidColorBrush(accent)
                    : new SolidColorBrush(System.Windows.Media.Color.FromArgb(40, 128, 128, 136)),
                VerticalAlignment = VerticalAlignment.Center,
                Child = isChecked.Value
                    ? new TextBlock
                    {
                        Text = "✓",
                        Foreground = System.Windows.Media.Brushes.White,
                        FontSize = 11,
                        FontWeight = FontWeights.Bold,
                        HorizontalAlignment = System.Windows.HorizontalAlignment.Center,
                        VerticalAlignment = VerticalAlignment.Center
                    }
                    : null
            };
            Grid.SetColumn(badge, 1);
            grid.Children.Add(badge);
        }

        rowBorder.Child = grid;
        rowBorder.MouseEnter += (_, _) => rowBorder.Background = hoverBg;
        rowBorder.MouseLeave += (_, _) => rowBorder.Background = System.Windows.Media.Brushes.Transparent;
        rowBorder.MouseLeftButtonUp += (_, _) =>
        {
            SafeClose();
            onClick();
        };

        return rowBorder;
    }

    private static Border MakeSeparator(System.Windows.Media.Brush brush) => new()
    {
        Height = 1,
        Background = brush,
        Margin = new Thickness(8, 4, 8, 4)
    };

    private void SafeClose()
    {
        try { Close(); } catch { }
    }
}
