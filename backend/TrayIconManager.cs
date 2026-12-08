using System.Drawing;
using System.Drawing.Drawing2D;
using System.Runtime.InteropServices;
using System.Windows.Threading;
using LiquidBattery.Bridge;
using LiquidBattery.Hardware;
using Forms = System.Windows.Forms;

namespace LiquidBattery;

/// <summary>
/// Manages the Windows system tray icon, rounded DWM Acrylic context menu, hover-peek card,
/// Dynamic Island notification banner + soft harmonic audio chimes, and live USB/HID/Bluetooth discovery.
/// </summary>
public sealed class TrayIconManager : IDisposable
{
    private const int WM_DEVICECHANGE = 0x0219;
    private const int WM_HOTKEY = 0x0312;
    private const int HOTKEY_ID = 0x4C42;
    private const uint MOD_ALT = 0x0001;
    private const uint MOD_SHIFT = 0x0004;
    private const uint MOD_NOREPEAT = 0x4000;
    private const uint VK_B = 0x42;

    private readonly Dispatcher _uiDispatcher;
    private readonly Forms.NotifyIcon _notifyIcon;
    private readonly BatteryMonitorService _monitor;
    private readonly PopupHostController _popupController;
    private readonly AppSettings _settings;
    private readonly Action _onQuit;
    private readonly UsbHotplugListenerWindow _hotplugWindow;
    private readonly HoverPeekWindow _hoverPeek;
    private readonly FloatingBannerWindow _floatingBanner;

    private readonly DispatcherTimer _hoverDelayTimer;
    private readonly DispatcherTimer _hoverLeaveTimer;
    private Point _lastHoverAnchorPx;
    private DateTime _lastHoverMoveUtc = DateTime.MinValue;

    private TrayContextMenuWindow? _activeMenu;
    private System.Threading.Timer? _usbDebounceTimer;
    private Icon? _currentIcon;
    private bool _disposed;

    [DllImport("user32.dll", SetLastError = true)]
    private static extern bool DestroyIcon(IntPtr hIcon);

    [DllImport("user32.dll", CharSet = CharSet.Auto)]
    private static extern uint RegisterWindowMessage(string lpString);

    [DllImport("user32.dll", SetLastError = true)]
    private static extern bool RegisterHotKey(IntPtr hWnd, int id, uint fsModifiers, uint vk);

    [DllImport("user32.dll", SetLastError = true)]
    private static extern bool UnregisterHotKey(IntPtr hWnd, int id);

    public TrayIconManager(
        Dispatcher uiDispatcher,
        BatteryMonitorService monitor,
        PopupHostController popupController,
        AppSettings settings,
        Action onQuit)
    {
        _uiDispatcher = uiDispatcher;
        _monitor = monitor;
        _popupController = popupController;
        _settings = settings;
        _onQuit = onQuit;

        _hoverPeek = new HoverPeekWindow(() => _ = _popupController.ShowAsync());
        _floatingBanner = new FloatingBannerWindow(() => _ = _popupController.ShowAsync());

        _hoverDelayTimer = new DispatcherTimer(DispatcherPriority.Normal, _uiDispatcher)
        {
            Interval = TimeSpan.FromMilliseconds(260)
        };
        _hoverDelayTimer.Tick += OnHoverDelayTick;

        _hoverLeaveTimer = new DispatcherTimer(DispatcherPriority.Normal, _uiDispatcher)
        {
            Interval = TimeSpan.FromMilliseconds(130)
        };
        _hoverLeaveTimer.Tick += OnHoverLeaveTick;

        _currentIcon = RenderRingIcon(null, false, _settings.AccentColor);

        _notifyIcon = new Forms.NotifyIcon
        {
            Icon = _currentIcon,
            Text = "LiquidBattery",
            Visible = true
        };

        _notifyIcon.MouseMove += OnTrayMouseMove;
        // Left-click fires on MouseDown for instant response (saves ~70-100ms vs MouseUp)
        _notifyIcon.MouseDown += (_, args) =>
        {
            if (args.Button == Forms.MouseButtons.Left)
            {
                HideHoverPeekNow();
                _popupController.ToggleFromTray();
            }
        };
        _notifyIcon.MouseUp += (_, args) =>
        {
            if (args.Button == Forms.MouseButtons.Right)
            {
                HideHoverPeekNow();
                ShowRoundedContextMenu();
            }
        };

        _hotplugWindow = new UsbHotplugListenerWindow(
            OnUsbDeviceChanged,
            RestoreTrayIcon,
            () =>
            {
                HideHoverPeekNow();
                _popupController.ToggleFromTray();
            });
        SyncGlobalHotkey();

        _monitor.SnapshotUpdated += OnSnapshotUpdated;
        _monitor.NotificationTriggered += OnNotificationTriggered;
    }

    private void OnTrayMouseMove(object? sender, Forms.MouseEventArgs e)
    {
        if (_disposed || !_settings.HoverPeekEnabled || _popupController.IsPopupOpen)
            return;

        if (_activeMenu != null && _activeMenu.IsVisible)
            return;

        _lastHoverAnchorPx = Forms.Cursor.Position;
        _lastHoverMoveUtc = DateTime.UtcNow;

        if (!_hoverPeek.IsShowing && !_hoverDelayTimer.IsEnabled)
        {
            _hoverDelayTimer.Start();
        }
    }

    private void OnHoverDelayTick(object? sender, EventArgs e)
    {
        _hoverDelayTimer.Stop();
        if (_disposed || !_settings.HoverPeekEnabled || _popupController.IsPopupOpen)
            return;

        if (_activeMenu != null && _activeMenu.IsVisible)
            return;

        var cur = Forms.Cursor.Position;
        int dx = Math.Abs(cur.X - _lastHoverAnchorPx.X);
        int dy = Math.Abs(cur.Y - _lastHoverAnchorPx.Y);
        if (dx <= 26 && dy <= 26)
        {
            _hoverPeek.ShowAtCursor(_monitor.GetCurrentSnapshot(), cur);
            _hoverLeaveTimer.Start();
        }
    }

    private void OnHoverLeaveTick(object? sender, EventArgs e)
    {
        if (_disposed || !_hoverPeek.IsShowing || _popupController.IsPopupOpen)
        {
            HideHoverPeekNow();
            return;
        }

        var cur = Forms.Cursor.Position;
        bool nearIcon = Math.Abs(cur.X - _lastHoverAnchorPx.X) <= 28 &&
                        Math.Abs(cur.Y - _lastHoverAnchorPx.Y) <= 28;
        bool insidePeek = _hoverPeek.IsPointInsideWindow(cur);

        if (nearIcon || insidePeek)
        {
            _lastHoverMoveUtc = DateTime.UtcNow;
            return;
        }

        if ((DateTime.UtcNow - _lastHoverMoveUtc).TotalMilliseconds >= 210)
        {
            HideHoverPeekNow();
        }
    }

    private void HideHoverPeekNow()
    {
        void ClosePeek()
        {
            _hoverDelayTimer.Stop();
            _hoverLeaveTimer.Stop();
            _hoverPeek.HidePeek();
        }
        if (_uiDispatcher.CheckAccess()) ClosePeek();
        else _uiDispatcher.BeginInvoke(ClosePeek);
    }

    private void OnNotificationTriggered(BatteryNotificationEvent ev)
    {
        if (_disposed) return;

        if (_settings.SoundEnabled)
        {
            switch (ev.EventKind)
            {
                case "charge_start":
                    SoftSoundPlayer.PlayChargeStart();
                    break;
                case "charge_full":
                    SoftSoundPlayer.PlayChargeFull();
                    break;
                default:
                    SoftSoundPlayer.PlayLowBattery();
                    break;
            }
        }

        _floatingBanner.ShowBanner(ev, _settings);
    }

    private void SyncGlobalHotkey()
    {
        if (_hotplugWindow.Handle == IntPtr.Zero) return;
        UnregisterHotKey(_hotplugWindow.Handle, HOTKEY_ID);
        if (_settings.GlobalHotkeyEnabled)
        {
            RegisterHotKey(_hotplugWindow.Handle, HOTKEY_ID, MOD_ALT | MOD_SHIFT | MOD_NOREPEAT, VK_B);
        }
    }

    private void ShowRoundedContextMenu()
    {
        _uiDispatcher.BeginInvoke(() =>
        {
            HideHoverPeekNow();
            try { _activeMenu?.Close(); } catch { }

            _activeMenu = new TrayContextMenuWindow(
                _settings,
                onOpenPopup: () => _ = _popupController.ShowAsync(),
                onRefresh: () => _ = _monitor.RefreshAsync(),
                onToggleImages: () =>
                {
                    _settings.UseRealDeviceImages = !_settings.UseRealDeviceImages;
                    SettingsStore.Save(_settings);
                    _ = _monitor.RefreshAsync();
                },
                onToggleAutoStart: () =>
                {
                    _settings.AutoStart = !_settings.AutoStart;
                    SettingsStore.Save(_settings);
                    _ = _monitor.RefreshAsync();
                },
                onQuit: _onQuit);

            _activeMenu.ShowNearCursor();
        });
    }

    private void RestoreTrayIcon()
    {
        _uiDispatcher.BeginInvoke(() =>
        {
            try
            {
                _notifyIcon.Visible = false;
                _notifyIcon.Visible = true;
            }
            catch { }
        });
    }

    public void SyncMenuState()
    {
        _uiDispatcher.BeginInvoke(() =>
        {
            SyncGlobalHotkey();
            OnSnapshotUpdated(_monitor.GetCurrentSnapshot());
        });
        _popupController.NotifySettingsUpdated();
    }

    private void OnUsbDeviceChanged()
    {
        _usbDebounceTimer?.Dispose();
        _usbDebounceTimer = new System.Threading.Timer(_ => _ = _monitor.RefreshAsync(), null, 850, Timeout.Infinite);
    }

    private void OnSnapshotUpdated(DeviceSnapshotPayload snapshot)
    {
        _uiDispatcher.BeginInvoke(() =>
        {
            try
            {
                // Respect per-device "Exclude from tray icon" setting when summarizing tray badge
                var trayEligible = snapshot.Devices
                    .Where(d => !d.ExcludeFromTray && d.BatteryPercent.HasValue)
                    .ToList();

                int? lowestPct = trayEligible.Count > 0
                    ? trayEligible.Min(d => d.BatteryPercent!.Value)
                    : null;
                bool anyCharging = trayEligible.Any(d => d.IsCharging);

                var nextIcon = RenderRingIcon(lowestPct, anyCharging, snapshot.Settings.AccentColor);
                var oldIcon = _currentIcon;
                _currentIcon = nextIcon;
                _notifyIcon.Icon = nextIcon;
                oldIcon?.Dispose();

                // When custom DWM HoverPeek is enabled, keep native WinForms tooltip empty so it doesn't clash visually
                if (snapshot.Settings.HoverPeekEnabled)
                {
                    _notifyIcon.Text = "";
                }
                else if (snapshot.Devices.Count == 0)
                {
                    _notifyIcon.Text = "LiquidBattery · 未检测到无线外设";
                }
                else
                {
                    var parts = snapshot.Devices.Take(3).Select(d =>
                    {
                        string label = string.IsNullOrWhiteSpace(d.CustomName) ? d.Name : d.CustomName!;
                        string val = d.BatteryPercent.HasValue ? $"{d.BatteryPercent}%" : (d.IsSleeping ? "休眠" : "在线");
                        return $"{label} {val}";
                    });
                    string tooltip = string.Join(" · ", parts);
                    _notifyIcon.Text = tooltip.Length > 63 ? tooltip[..62] + "…" : tooltip;
                }
            }
            catch
            {
            }
        });
    }

    private static Icon RenderRingIcon(int? percent, bool charging, string? accentHex)
    {
        const int size = 32;
        using var bmp = new Bitmap(size, size, System.Drawing.Imaging.PixelFormat.Format32bppArgb);
        using var g = Graphics.FromImage(bmp);
        g.SmoothingMode = SmoothingMode.AntiAlias;
        g.PixelOffsetMode = PixelOffsetMode.HighQuality;
        g.Clear(Color.Transparent);

        bool darkTaskbar = SettingsStore.IsWindowsDarkMode();
        Color trackColor = darkTaskbar ? Color.FromArgb(85, 255, 255, 255) : Color.FromArgb(70, 0, 0, 0);

        var accentMedia = Win11DwmHelper.ParseHexColor(accentHex, System.Windows.Media.Color.FromRgb(10, 132, 255));
        Color accentColor = Color.FromArgb(255, accentMedia.R, accentMedia.G, accentMedia.B);

        Color ringColor;
        if (!percent.HasValue)
            ringColor = accentColor;
        else if (charging)
            ringColor = Color.FromArgb(255, 48, 209, 88);
        else if (percent.Value <= 20)
            ringColor = Color.FromArgb(255, 255, 69, 58);
        else if (percent.Value <= 35)
            ringColor = Color.FromArgb(255, 255, 214, 10);
        else
            ringColor = Color.FromArgb(255, 52, 199, 89);

        using (var bgBrush = new SolidBrush(darkTaskbar ? Color.FromArgb(65, 20, 24, 34) : Color.FromArgb(225, 245, 248, 255)))
        {
            g.FillEllipse(bgBrush, 1.5f, 1.5f, size - 3f, size - 3f);
        }

        var rect = new RectangleF(4.2f, 4.2f, size - 8.4f, size - 8.4f);
        using (var trackPen = new Pen(trackColor, 4.6f))
        {
            g.DrawEllipse(trackPen, rect);
        }

        float sweep = percent.HasValue ? (float)(Math.Clamp(percent.Value, 5, 100) / 100.0 * 360.0) : 270f;
        using (var progPen = new Pen(ringColor, 4.6f) { StartCap = LineCap.Round, EndCap = LineCap.Round })
        {
            g.DrawArc(progPen, rect, -90f, sweep);
        }

        using var centerBrush = new SolidBrush(darkTaskbar ? Color.White : Color.FromArgb(240, 28, 28, 30));
        if (charging)
        {
            var bolt = new PointF[]
            {
                new(17.5f, 9.5f), new(12.2f, 16.8f), new(15.8f, 16.8f),
                new(14.5f, 22.5f), new(19.8f, 15.2f), new(16.2f, 15.2f)
            };
            using var boltBrush = new SolidBrush(ringColor);
            g.FillPolygon(boltBrush, bolt);
        }
        else
        {
            g.FillEllipse(centerBrush, 13.2f, 13.2f, 5.6f, 5.6f);
        }

        IntPtr hIcon = bmp.GetHicon();
        try
        {
            using var tmp = Icon.FromHandle(hIcon);
            return (Icon)tmp.Clone();
        }
        finally
        {
            DestroyIcon(hIcon);
        }
    }

    public void Dispose()
    {
        if (_disposed) return;
        _disposed = true;
        _monitor.SnapshotUpdated -= OnSnapshotUpdated;
        _monitor.NotificationTriggered -= OnNotificationTriggered;
        _hoverDelayTimer.Stop();
        _hoverLeaveTimer.Stop();
        if (_hotplugWindow.Handle != IntPtr.Zero)
        {
            UnregisterHotKey(_hotplugWindow.Handle, HOTKEY_ID);
        }
        _usbDebounceTimer?.Dispose();
        try { _activeMenu?.Close(); } catch { }
        try { _hoverPeek.Close(); } catch { }
        _floatingBanner.Cleanup();
        _hotplugWindow.Dispose();
        _notifyIcon.Visible = false;
        _notifyIcon.Dispose();
        _currentIcon?.Dispose();
    }

    private sealed class UsbHotplugListenerWindow : Forms.NativeWindow, IDisposable
    {
        private readonly Action _onDeviceChanged;
        private readonly Action _onTaskbarCreated;
        private readonly Action _onHotkeyPressed;
        private readonly uint _taskbarCreatedMsg;
        private readonly List<IntPtr> _notifyHandles = new();

        public UsbHotplugListenerWindow(Action onDeviceChanged, Action onTaskbarCreated, Action onHotkeyPressed)
        {
            _onDeviceChanged = onDeviceChanged;
            _onTaskbarCreated = onTaskbarCreated;
            _onHotkeyPressed = onHotkeyPressed;
            _taskbarCreatedMsg = RegisterWindowMessage("TaskbarCreated");
            CreateHandle(new Forms.CreateParams
            {
                Caption = "LiquidBatteryUsbListener",
                Style = 0,
                ExStyle = 0,
            });

            // Explicitly subscribe to USB, HID, Classic Bluetooth, and BLE device interface arrivals/removals
            // so 2.4G dongles and Bluetooth peripherals are auto-discovered instantly!
            if (Handle != IntPtr.Zero)
            {
                Guid[] guids =
                {
                    Win32Hid.GUID_DEVINTERFACE_USB_DEVICE,
                    Win32Hid.GUID_DEVINTERFACE_HID,
                    Win32Hid.GUID_BTHPORT_DEVICE_INTERFACE,
                    Win32Hid.GUID_BLUETOOTHLE_DEVICE_INTERFACE
                };
                foreach (var g in guids)
                {
                    var h = Win32Hid.RegisterInterfaceNotification(Handle, g);
                    if (h != IntPtr.Zero) _notifyHandles.Add(h);
                }
            }
        }

        protected override void WndProc(ref Forms.Message m)
        {
            if (m.Msg == WM_DEVICECHANGE)
            {
                _onDeviceChanged();
            }
            else if (m.Msg == WM_HOTKEY && m.WParam.ToInt32() == HOTKEY_ID)
            {
                _onHotkeyPressed();
            }
            else if (_taskbarCreatedMsg != 0 && m.Msg == (int)_taskbarCreatedMsg)
            {
                _onTaskbarCreated();
            }
            base.WndProc(ref m);
        }

        public void Dispose()
        {
            foreach (var h in _notifyHandles)
            {
                try { Win32Hid.UnregisterDeviceNotification(h); } catch { }
            }
            _notifyHandles.Clear();

            if (Handle != IntPtr.Zero)
            {
                DestroyHandle();
            }
        }
    }
}
