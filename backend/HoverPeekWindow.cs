using System.Windows;
using System.Windows.Controls;
using System.Windows.Interop;
using System.Windows.Media;
using LiquidBattery.Bridge;
using LiquidBattery.Hardware;
using Forms = System.Windows.Forms;

namespace LiquidBattery;

/// <summary>
/// Non-activating Windows 11 DWM Acrylic rounded hover-peek card that displays ALL visible
/// wireless peripherals at a glance when hovering over the system tray icon (breaking past
/// Windows NotifyIcon's 63/127-character plain text tooltip limit).
/// </summary>
public sealed class HoverPeekWindow : Window
{
    private readonly Action _onClickOpenMain;
    private IntPtr _hwnd;
    private bool _isVisible;

    public bool IsShowing => _isVisible && IsVisible;

    public HoverPeekWindow(Action onClickOpenMain)
    {
        _onClickOpenMain = onClickOpenMain;

        Width = 266;
        SizeToContent = SizeToContent.Height;
        ShowActivated = false;

        Win11DwmHelper.ConfigureFramelessAcrylicFlyout(this, SettingsStore.IsWindowsDarkMode());

        SourceInitialized += (_, _) =>
        {
            _hwnd = new WindowInteropHelper(this).Handle;
            Win11DwmHelper.ApplyHwndAcrylicAndRoundCorners(_hwnd, SettingsStore.IsWindowsDarkMode(), noActivate: true);
        };

        MouseLeftButtonUp += (_, _) =>
        {
            HidePeek();
            _onClickOpenMain();
        };
    }

    public void ShowAtCursor(DeviceSnapshotPayload snapshot, System.Drawing.Point anchorCursorPx)
    {
        bool isDark = snapshot.Settings.EffectiveDarkMode();
        Content = BuildCard(snapshot, isDark);

        if (_hwnd != IntPtr.Zero)
        {
            Win11DwmHelper.UpdateDarkMode(_hwnd, isDark);
        }

        // Measure dynamic height before positioning above taskbar
        Measure(new System.Windows.Size(Width, double.PositiveInfinity));
        double cardH = Math.Clamp(DesiredSize.Height, 64, 420);

        var screen = Forms.Screen.FromPoint(anchorCursorPx);
        var work = screen.WorkingArea;

        var dpi = VisualTreeHelper.GetDpi(this);
        double sx = dpi.DpiScaleX;
        double sy = dpi.DpiScaleY;

        double cursorDipX = anchorCursorPx.X / sx;
        double workLeftDip = work.Left / sx;
        double workRightDip = work.Right / sx;
        double workTopDip = work.Top / sy;
        double workBottomDip = work.Bottom / sy;

        double left = Math.Clamp(cursorDipX - Width / 2.0, workLeftDip + 8, workRightDip - Width - 8);
        double top = Math.Max(workTopDip + 8, workBottomDip - cardH - 10);

        Left = left;
        Top = top;
        _isVisible = true;
        if (!IsVisible)
        {
            Show();
        }
    }

    public void HidePeek()
    {
        _isVisible = false;
        if (IsVisible)
        {
            Hide();
        }
    }

    public bool IsPointInsideWindow(System.Drawing.Point screenPt)
    {
        if (!IsVisible) return false;
        var dpi = VisualTreeHelper.GetDpi(this);
        double x = screenPt.X / dpi.DpiScaleX;
        double y = screenPt.Y / dpi.DpiScaleY;
        const double pad = 10;
        return x >= Left - pad && x <= Left + ActualWidth + pad &&
               y >= Top - pad && y <= Top + ActualHeight + pad;
    }

    private UIElement BuildCard(DeviceSnapshotPayload snapshot, bool isDark)
    {
        var accent = Win11DwmHelper.ParseHexColor(snapshot.Settings.AccentColor, System.Windows.Media.Color.FromRgb(10, 132, 255));
        var textPrimary = new SolidColorBrush(isDark
            ? System.Windows.Media.Color.FromArgb(245, 255, 255, 255)
            : System.Windows.Media.Color.FromArgb(240, 22, 26, 36));
        var textSecondary = new SolidColorBrush(isDark
            ? System.Windows.Media.Color.FromArgb(165, 235, 235, 245)
            : System.Windows.Media.Color.FromArgb(155, 36, 42, 56));
        var outerTint = new SolidColorBrush(isDark
            ? System.Windows.Media.Color.FromArgb(135, 22, 24, 34)
            : System.Windows.Media.Color.FromArgb(165, 250, 252, 255));
        var borderTint = new SolidColorBrush(isDark
            ? System.Windows.Media.Color.FromArgb(50, 255, 255, 255)
            : System.Windows.Media.Color.FromArgb(190, 255, 255, 255));
        var trackBg = new SolidColorBrush(isDark
            ? System.Windows.Media.Color.FromArgb(42, 255, 255, 255)
            : System.Windows.Media.Color.FromArgb(28, 15, 23, 42));

        var rootStack = new StackPanel { Margin = new Thickness(12, 10, 12, 10) };

        // Header row
        var header = new Grid { Margin = new Thickness(0, 0, 0, 8) };
        header.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
        header.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });

        var titleStack = new StackPanel { Orientation = System.Windows.Controls.Orientation.Horizontal, VerticalAlignment = VerticalAlignment.Center };
        titleStack.Children.Add(new Border
        {
            Width = 7,
            Height = 7,
            CornerRadius = new CornerRadius(4),
            Background = new SolidColorBrush(accent),
            Margin = new Thickness(0, 0, 6, 0),
            VerticalAlignment = VerticalAlignment.Center
        });
        titleStack.Children.Add(new TextBlock
        {
            Text = "外设电量速览",
            Foreground = textPrimary,
            FontSize = 12,
            FontWeight = FontWeights.SemiBold,
            FontFamily = new System.Windows.Media.FontFamily("Segoe UI Variable Text, Microsoft YaHei UI")
        });
        Grid.SetColumn(titleStack, 0);
        header.Children.Add(titleStack);

        var countText = new TextBlock
        {
            Text = $"{snapshot.Devices.Count} 台在线",
            Foreground = textSecondary,
            FontSize = 11,
            VerticalAlignment = VerticalAlignment.Center,
            FontFamily = new System.Windows.Media.FontFamily("Segoe UI Variable Text, Microsoft YaHei UI")
        };
        Grid.SetColumn(countText, 1);
        header.Children.Add(countText);
        rootStack.Children.Add(header);

        if (snapshot.Devices.Count == 0)
        {
            rootStack.Children.Add(new TextBlock
            {
                Text = "暂未检测到无线外设，点击查看所有设备",
                Foreground = textSecondary,
                FontSize = 11.5,
                Margin = new Thickness(0, 4, 0, 2),
                FontFamily = new System.Windows.Media.FontFamily("Segoe UI Variable Text, Microsoft YaHei UI")
            });
        }
        else
        {
            foreach (var d in snapshot.Devices)
            {
                rootStack.Children.Add(BuildDeviceRow(d, textPrimary, textSecondary, trackBg, isDark));
            }
        }

        return new Border
        {
            Background = outerTint,
            BorderBrush = borderTint,
            BorderThickness = new Thickness(1),
            CornerRadius = new CornerRadius(10),
            Cursor = System.Windows.Input.Cursors.Hand,
            Child = rootStack
        };
    }

    private static UIElement BuildDeviceRow(
        DeviceBatteryInfo d,
        System.Windows.Media.Brush textPrimary,
        System.Windows.Media.Brush textSecondary,
        System.Windows.Media.Brush trackBg,
        bool isDark)
    {
        var barColor = ResolveDeviceColor(d);
        string name = string.IsNullOrWhiteSpace(d.CustomName) ? d.Name : d.CustomName!;
        string connTag = d.Connection switch
        {
            "usb24g" => "2.4G",
            "bluetooth" => "蓝牙",
            "usbWired" => "有线",
            "xinput" => "XInput",
            _ => "本机"
        };

        var outer = new StackPanel { Margin = new Thickness(0, 3.5, 0, 3.5) };

        var topRow = new Grid();
        topRow.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
        topRow.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });

        var leftInfo = new StackPanel { Orientation = System.Windows.Controls.Orientation.Horizontal, VerticalAlignment = VerticalAlignment.Center };
        leftInfo.Children.Add(new TextBlock
        {
            Text = name,
            Foreground = textPrimary,
            FontSize = 12,
            FontWeight = FontWeights.Medium,
            TextTrimming = TextTrimming.CharacterEllipsis,
            MaxWidth = 140,
            FontFamily = new System.Windows.Media.FontFamily("Segoe UI Variable Text, Microsoft YaHei UI")
        });
        leftInfo.Children.Add(new TextBlock
        {
            Text = $" · {connTag}",
            Foreground = textSecondary,
            FontSize = 10.5,
            VerticalAlignment = VerticalAlignment.Center,
            FontFamily = new System.Windows.Media.FontFamily("Segoe UI Variable Text, Microsoft YaHei UI")
        });
        Grid.SetColumn(leftInfo, 0);
        topRow.Children.Add(leftInfo);

        string pctText = d.BatteryPercent.HasValue
            ? $"{(d.IsCharging ? "⚡" : "")}{d.BatteryPercent}%"
            : (d.IsSleeping ? "休眠" : "在线");

        string rightDetail = pctText;
        if (d.EstimatedRemainingMinutes.HasValue && !d.IsCharging)
        {
            int mins = d.EstimatedRemainingMinutes.Value;
            string rem = mins >= 60 ? $"约{mins / 60}h" : $"约{mins}m";
            rightDetail = $"{rem} · {pctText}";
        }

        var pctBlock = new TextBlock
        {
            Text = rightDetail,
            Foreground = d.IsCharging || (d.BatteryPercent.HasValue && d.BatteryPercent.Value <= 20)
                ? new SolidColorBrush(barColor)
                : textPrimary,
            FontSize = 12,
            FontWeight = FontWeights.SemiBold,
            VerticalAlignment = VerticalAlignment.Center,
            FontFamily = new System.Windows.Media.FontFamily("Segoe UI Variable Text, Microsoft YaHei UI")
        };
        Grid.SetColumn(pctBlock, 1);
        topRow.Children.Add(pctBlock);
        outer.Children.Add(topRow);

        // Smooth thin progress bar
        double ratio = d.BatteryPercent.HasValue ? Math.Clamp(d.BatteryPercent.Value / 100.0, 0.04, 1.0) : 0.15;
        var barTrack = new Border
        {
            Height = 4,
            CornerRadius = new CornerRadius(2),
            Background = trackBg,
            Margin = new Thickness(0, 4, 0, 0),
            ClipToBounds = true
        };
        var barFill = new Border
        {
            HorizontalAlignment = System.Windows.HorizontalAlignment.Left,
            Width = 240.0 * ratio,
            CornerRadius = new CornerRadius(2),
            Background = new SolidColorBrush(d.IsSleeping
                ? (isDark ? System.Windows.Media.Color.FromArgb(140, 142, 142, 147) : System.Windows.Media.Color.FromArgb(150, 120, 124, 134))
                : barColor)
        };
        barTrack.Child = barFill;
        outer.Children.Add(barTrack);

        return outer;
    }

    private static System.Windows.Media.Color ResolveDeviceColor(DeviceBatteryInfo d)
    {
        if (!string.IsNullOrWhiteSpace(d.CustomColor))
        {
            return Win11DwmHelper.ParseHexColor(d.CustomColor, System.Windows.Media.Color.FromRgb(48, 209, 88));
        }
        if (d.IsCharging) return System.Windows.Media.Color.FromRgb(48, 209, 88);
        if (!d.BatteryPercent.HasValue) return System.Windows.Media.Color.FromRgb(10, 132, 255);
        if (d.BatteryPercent.Value <= 20) return System.Windows.Media.Color.FromRgb(255, 69, 58);
        if (d.BatteryPercent.Value <= 35) return System.Windows.Media.Color.FromRgb(255, 214, 10);
        return System.Windows.Media.Color.FromRgb(52, 199, 89);
    }
}
