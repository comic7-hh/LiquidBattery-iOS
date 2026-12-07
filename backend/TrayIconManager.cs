using System.Drawing;
using System.Drawing.Drawing2D;
using System.Runtime.InteropServices;
using System.Windows.Threading;
using LiquidBattery.Bridge;
using LiquidBattery.Hardware;
using Forms = System.Windows.Forms;

namespace LiquidBattery;

/// <summary>
/// Manages the Windows system tray icon, rounded DWM Acrylic context menu, and hidden
/// Win32 message window for WM_DEVICECHANGE + TaskbarCreated.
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
    private TrayContextMenuWindow? _activeMenu;
    private System.Threading.Timer? _usbDebounceTimer;
    private Icon? _currentIcon;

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

        _currentIcon = RenderRingIcon(null, false);

        _notifyIcon = new Forms.NotifyIcon
        {
            Icon = _currentIcon,
            Text = "LiquidBattery · 正在探测外设...",
            Visible = true
        };

        _notifyIcon.MouseUp += (_, args) =>
        {
            if (args.Button == Forms.MouseButtons.Left)
            {
                _popupController.ToggleFromTray();
            }
            else if (args.Button == Forms.MouseButtons.Right)
            {
                ShowRoundedContextMenu();
            }
        };

        _hotplugWindow = new UsbHotplugListenerWindow(
            OnUsbDeviceChanged,
            RestoreTrayIcon,
            () => _popupController.ToggleFromTray());
        SyncGlobalHotkey();
        _monitor.SnapshotUpdated += OnSnapshotUpdated;
        _monitor.LowBatteryTriggered += OnLowBatteryTriggered;
    }

    private void OnLowBatteryTriggered(DeviceBatteryInfo device)
    {
        _uiDispatcher.BeginInvoke(() =>
        {
            try
            {
                string label = string.IsNullOrWhiteSpace(device.CustomName) ? device.Name : device.CustomName!;
                _notifyIcon.ShowBalloonTip(
                    4500,
                    "外设低电量预警",
                    $"{label} 当前剩余电量 {device.BatteryPercent}%，请及时充电。",
                    Forms.ToolTipIcon.Warning);
            }
            catch { }
        });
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
        _uiDispatcher.BeginInvoke(SyncGlobalHotkey);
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
                var validBatteries = snapshot.Devices
                    .Where(d => d.BatteryPercent.HasValue)
                    .ToList();

                int? lowestPct = validBatteries.Count > 0
                    ? validBatteries.Min(d => d.BatteryPercent!.Value)
                    : null;
                bool anyCharging = validBatteries.Any(d => d.IsCharging);

                var nextIcon = RenderRingIcon(lowestPct, anyCharging);
                var oldIcon = _currentIcon;
                _currentIcon = nextIcon;
                _notifyIcon.Icon = nextIcon;
                oldIcon?.Dispose();

                string tooltip;
                if (snapshot.Devices.Count == 0)
                {
                    tooltip = "LiquidBattery · 未检测到无线外设";
                }
                else
                {
                    var parts = snapshot.Devices.Take(3).Select(d =>
                    {
                        string label = string.IsNullOrWhiteSpace(d.CustomName) ? d.Name : d.CustomName!;
                        string val = d.BatteryPercent.HasValue ? $"{d.BatteryPercent}%" : (d.IsSleeping ? "休眠" : "在线");
                        return $"{label} {val}";
                    });
                    tooltip = string.Join(" · ", parts);
                }

                _notifyIcon.Text = tooltip.Length > 63 ? tooltip[..62] + "…" : tooltip;
            }
            catch
            {
            }
        });
    }

    private static Icon RenderRingIcon(int? percent, bool charging)
    {
        const int size = 32;
        using var bmp = new Bitmap(size, size, System.Drawing.Imaging.PixelFormat.Format32bppArgb);
        using var g = Graphics.FromImage(bmp);
        g.SmoothingMode = SmoothingMode.AntiAlias;
        g.PixelOffsetMode = PixelOffsetMode.HighQuality;
        g.Clear(Color.Transparent);

        bool darkTaskbar = SettingsStore.IsWindowsDarkMode();
        Color trackColor = darkTaskbar ? Color.FromArgb(85, 255, 255, 255) : Color.FromArgb(70, 0, 0, 0);

        Color ringColor;
        if (!percent.HasValue)
            ringColor = Color.FromArgb(255, 10, 132, 255);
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
        _monitor.SnapshotUpdated -= OnSnapshotUpdated;
        _monitor.LowBatteryTriggered -= OnLowBatteryTriggered;
        if (_hotplugWindow.Handle != IntPtr.Zero)
        {
            UnregisterHotKey(_hotplugWindow.Handle, HOTKEY_ID);
        }
        _usbDebounceTimer?.Dispose();
        try { _activeMenu?.Close(); } catch { }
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
            if (Handle != IntPtr.Zero)
            {
                DestroyHandle();
            }
        }
    }
}
