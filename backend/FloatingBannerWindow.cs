using System.Windows;
using System.Windows.Controls;
using System.Windows.Interop;
using System.Windows.Media;
using System.Windows.Media.Animation;
using LiquidBattery.Bridge;
using LiquidBattery.Hardware;

namespace LiquidBattery;

/// <summary>
/// Non-activating iOS 26 Dynamic Island-inspired desktop notification pill for battery events
/// (1-hour low warning, charge started, charge full). Never steals focus from games or apps.
/// </summary>
public sealed class FloatingBannerWindow : Window
{
    private readonly Action _onClickOpenMain;
    private IntPtr _hwnd;
    private System.Threading.Timer? _autoDismissTimer;
    private bool _disposed;

    public FloatingBannerWindow(Action onClickOpenMain)
    {
        _onClickOpenMain = onClickOpenMain;

        Width = 312;
        Height = 68;
        ShowActivated = false;

        Win11DwmHelper.ConfigureFramelessAcrylicFlyout(this, SettingsStore.IsWindowsDarkMode());

        SourceInitialized += (_, _) =>
        {
            _hwnd = new WindowInteropHelper(this).Handle;
            Win11DwmHelper.ApplyHwndAcrylicAndRoundCorners(_hwnd, SettingsStore.IsWindowsDarkMode(), noActivate: true);
        };

        MouseLeftButtonUp += (_, _) =>
        {
            DismissNow();
            _onClickOpenMain();
        };
    }

    public void ShowBanner(BatteryNotificationEvent ev, AppSettings settings)
    {
        if (_disposed) return;

        Dispatcher.BeginInvoke(() =>
        {
            if (_disposed) return;

            bool isDark = settings.EffectiveDarkMode();
            Content = BuildPillContent(ev, isDark);

            if (_hwnd != IntPtr.Zero)
            {
                Win11DwmHelper.UpdateDarkMode(_hwnd, isDark);
            }

            var (dipLeft, dipTop) = Win11DwmHelper.AnchorAboveTaskbarRight(this, Width, Height, marginRight: 16, marginBottom: 14);
            Left = dipLeft;
            Top = dipTop;

            Opacity = 0;
            if (!IsVisible) Show();

            var fadeIn = new DoubleAnimation(0, 1, TimeSpan.FromMilliseconds(180))
            {
                EasingFunction = new CubicEase { EasingMode = EasingMode.EaseOut }
            };
            BeginAnimation(OpacityProperty, fadeIn);

            _autoDismissTimer?.Dispose();
            _autoDismissTimer = new System.Threading.Timer(_ => BeginFadeOut(), null, 4300, Timeout.Infinite);
        });
    }

    private void BeginFadeOut()
    {
        if (_disposed) return;
        Dispatcher.BeginInvoke(() =>
        {
            if (_disposed || !IsVisible) return;
            var fadeOut = new DoubleAnimation(Opacity, 0, TimeSpan.FromMilliseconds(220))
            {
                EasingFunction = new CubicEase { EasingMode = EasingMode.EaseIn }
            };
            fadeOut.Completed += (_, _) =>
            {
                if (!_disposed) Hide();
            };
            BeginAnimation(OpacityProperty, fadeOut);
        });
    }

    public void DismissNow()
    {
        _autoDismissTimer?.Dispose();
        if (IsVisible) Hide();
    }

    private static UIElement BuildPillContent(BatteryNotificationEvent ev, bool isDark)
    {
        System.Windows.Media.Color badgeColor;
        string glyph;
        switch (ev.EventKind)
        {
            case "charge_start":
                badgeColor = System.Windows.Media.Color.FromRgb(48, 209, 88);
                glyph = "⚡";
                break;
            case "charge_full":
                badgeColor = System.Windows.Media.Color.FromRgb(52, 199, 89);
                glyph = "✓";
                break;
            default:
                badgeColor = System.Windows.Media.Color.FromRgb(255, 69, 58);
                glyph = "!";
                break;
        }

        var textPrimary = new SolidColorBrush(isDark
            ? System.Windows.Media.Color.FromArgb(248, 255, 255, 255)
            : System.Windows.Media.Color.FromArgb(245, 22, 26, 36));
        var textSecondary = new SolidColorBrush(isDark
            ? System.Windows.Media.Color.FromArgb(185, 235, 235, 245)
            : System.Windows.Media.Color.FromArgb(170, 36, 42, 56));
        var outerTint = new SolidColorBrush(isDark
            ? System.Windows.Media.Color.FromArgb(150, 22, 24, 34)
            : System.Windows.Media.Color.FromArgb(175, 250, 252, 255));
        var borderTint = new SolidColorBrush(System.Windows.Media.Color.FromArgb(95, badgeColor.R, badgeColor.G, badgeColor.B));

        var grid = new Grid { Margin = new Thickness(12, 10, 12, 10) };
        grid.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
        grid.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
        grid.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });

        var iconCircle = new Border
        {
            Width = 36,
            Height = 36,
            CornerRadius = new CornerRadius(18),
            Background = new SolidColorBrush(System.Windows.Media.Color.FromArgb(46, badgeColor.R, badgeColor.G, badgeColor.B)),
            BorderBrush = new SolidColorBrush(System.Windows.Media.Color.FromArgb(120, badgeColor.R, badgeColor.G, badgeColor.B)),
            BorderThickness = new Thickness(1),
            Margin = new Thickness(0, 0, 10, 0),
            VerticalAlignment = VerticalAlignment.Center,
            Child = new TextBlock
            {
                Text = glyph,
                Foreground = new SolidColorBrush(badgeColor),
                FontSize = 15,
                FontWeight = FontWeights.Bold,
                HorizontalAlignment = System.Windows.HorizontalAlignment.Center,
                VerticalAlignment = VerticalAlignment.Center
            }
        };
        Grid.SetColumn(iconCircle, 0);
        grid.Children.Add(iconCircle);

        var textStack = new StackPanel { VerticalAlignment = VerticalAlignment.Center };
        textStack.Children.Add(new TextBlock
        {
            Text = ev.Title,
            Foreground = textPrimary,
            FontSize = 12.5,
            FontWeight = FontWeights.SemiBold,
            TextTrimming = TextTrimming.CharacterEllipsis,
            FontFamily = new System.Windows.Media.FontFamily("Segoe UI Variable Text, Microsoft YaHei UI")
        });
        textStack.Children.Add(new TextBlock
        {
            Text = ev.Message,
            Foreground = textSecondary,
            FontSize = 11,
            Margin = new Thickness(0, 2, 0, 0),
            TextTrimming = TextTrimming.CharacterEllipsis,
            FontFamily = new System.Windows.Media.FontFamily("Segoe UI Variable Text, Microsoft YaHei UI")
        });
        Grid.SetColumn(textStack, 1);
        grid.Children.Add(textStack);

        if (ev.Device.BatteryPercent.HasValue)
        {
            var pctBadge = new Border
            {
                CornerRadius = new CornerRadius(10),
                Padding = new Thickness(7, 3, 7, 3),
                Margin = new Thickness(8, 0, 0, 0),
                VerticalAlignment = VerticalAlignment.Center,
                Background = new SolidColorBrush(System.Windows.Media.Color.FromArgb(40, badgeColor.R, badgeColor.G, badgeColor.B)),
                Child = new TextBlock
                {
                    Text = $"{ev.Device.BatteryPercent}%",
                    Foreground = new SolidColorBrush(badgeColor),
                    FontSize = 12,
                    FontWeight = FontWeights.Bold,
                    FontFamily = new System.Windows.Media.FontFamily("Segoe UI Variable Text, Microsoft YaHei UI")
                }
            };
            Grid.SetColumn(pctBadge, 2);
            grid.Children.Add(pctBadge);
        }

        return new Border
        {
            Background = outerTint,
            BorderBrush = borderTint,
            BorderThickness = new Thickness(1),
            CornerRadius = new CornerRadius(12),
            Cursor = System.Windows.Input.Cursors.Hand,
            Child = grid
        };
    }

    public void Cleanup()
    {
        if (_disposed) return;
        _disposed = true;
        _autoDismissTimer?.Dispose();
        try { Close(); } catch { }
    }
}
