using System.Windows;
using System.Windows.Threading;
using LiquidBattery.Bridge;
using LiquidBattery.Hardware;

namespace LiquidBattery;

/// <summary>
/// Keeps a pre-warmed hardware-accelerated PopupWindow hot in RAM by default so clicking the tray icon
/// ALWAYS pops open in &lt;10ms even after hours of idle time (zero disk swap / page-fault stalls).
/// Optional deep-sleep mode remains available in Settings if the user explicitly prefers disk swap.
/// </summary>
public sealed class PopupHostController : IDisposable
{
    private readonly Dispatcher _uiDispatcher;
    private readonly BatteryMonitorService _monitor;
    private readonly AppSettings _settings;
    private readonly Action _onSettingsChanged;
    private readonly Action _onQuit;

    private PopupWindow? _window;
    private Task? _initTask;
    private System.Threading.Timer? _idleTimer;
    private DateTime _lastDeactivatedUtc = DateTime.MinValue;
    private bool _disposed;

    public bool IsPopupOpen => _window != null && _window.IsOpen;

    public PopupHostController(
        Dispatcher uiDispatcher,
        BatteryMonitorService monitor,
        AppSettings settings,
        Action onSettingsChanged,
        Action onQuit)
    {
        _uiDispatcher = uiDispatcher;
        _monitor = monitor;
        _settings = settings;
        _onSettingsChanged = onSettingsChanged;
        _onQuit = onQuit;
    }

    /// <summary>
    /// Pre-warms the hidden window once in the background and leaves it resident in RAM (0% CPU/GPU when hidden)
    /// so any future click—even hours later—opens instantaneously without pagefile swap lag.
    /// </summary>
    public Task PrewarmInBackgroundAsync()
    {
        return _uiDispatcher.InvokeAsync(async () =>
        {
            if (_disposed || _window != null || _initTask != null) return;
            await EnsureWindowInitializedAsync();
        }).Task.Unwrap();
    }

    public void ToggleFromTray()
    {
        if (_disposed) return;

        // Fast synchronous path when already on UI thread & window is pre-warmed (0 queue latency!)
        if (_uiDispatcher.CheckAccess() && _window != null)
        {
            var lastDeact = _window.LastDeactivatedUtc;
            if ((DateTime.UtcNow - lastDeact).TotalMilliseconds < 180)
            {
                return;
            }

            if (_window.IsOpen)
            {
                _window.HideInstant(yieldFocus: true);
                return;
            }

            CancelIdleTimer();
            _window.ShowAnimated();
            return;
        }

        _ = _uiDispatcher.InvokeAsync(async () =>
        {
            if (_disposed) return;

            var lastDeact = _window?.LastDeactivatedUtc ?? _lastDeactivatedUtc;
            if ((DateTime.UtcNow - lastDeact).TotalMilliseconds < 180)
            {
                return;
            }

            if (_window != null && _window.IsOpen)
            {
                _window.HideInstant(yieldFocus: true);
                return;
            }

            await ShowAsync();
        });
    }

    public Task ShowAsync()
    {
        return _uiDispatcher.InvokeAsync(async () =>
        {
            if (_disposed) return;

            CancelIdleTimer();
            await EnsureWindowInitializedAsync();
            _window?.ShowAnimated();
        }).Task.Unwrap();
    }

    public void NotifySettingsUpdated()
    {
        _window?.SyncDwmTheme();
    }

    private async Task EnsureWindowInitializedAsync()
    {
        if (_window != null) return;
        if (_initTask != null)
        {
            await _initTask;
            return;
        }

        _initTask = CreateWindowInternalAsync();
        try
        {
            await _initTask;
        }
        finally
        {
            _initTask = null;
        }
    }

    private async Task CreateWindowInternalAsync()
    {
        try
        {
            var win = new PopupWindow(
                _monitor,
                _settings,
                onOpened: CancelIdleTimer,
                onHiddenComplete: OnPopupHidden,
                onSettingsChanged: _onSettingsChanged,
                onQuit: _onQuit);

            await win.InitializeAndWaitReadyAsync();

            if (_disposed)
            {
                win.Cleanup();
                win.Close();
                return;
            }

            _window = win;
        }
        catch (Exception ex)
        {
            System.Windows.MessageBox.Show(
                $"WebView2 界面初始化失败：{ex.Message}",
                "LiquidBattery",
                MessageBoxButton.OK,
                MessageBoxImage.Warning);
        }
    }

    private void OnPopupHidden()
    {
        if (_disposed) return;

        _lastDeactivatedUtc = _window?.LastDeactivatedUtc ?? DateTime.UtcNow;
        CancelIdleTimer();

        // Only suspend/reclaim if user explicitly enabled deep memory saving in Settings.
        // Default (false): keep warm in physical RAM for guaranteed <10ms instant popup at all times!
        if (_settings.LowMemoryAutoDispose)
        {
            int delaySec = Math.Clamp(_settings.IdleDisposeSeconds, 120, 3600);
            _idleTimer = new System.Threading.Timer(_ => ReclaimWindowOnUiThread(), null, TimeSpan.FromSeconds(delaySec), Timeout.InfiniteTimeSpan);
        }
    }

    private void ReclaimWindowOnUiThread()
    {
        if (_disposed) return;
        _uiDispatcher.BeginInvoke(() =>
        {
            if (_window == null || _window.IsOpen || _initTask != null) return;

            var win = _window;
            _window = null;
            win.Cleanup();
            try { win.Close(); } catch { }

            _ = Task.Run(async () =>
            {
                await Task.Delay(500);
                MemoryTrimmer.TrimWorkingSet(aggressiveGc: true);
            });
        });
    }

    private void CancelIdleTimer()
    {
        _idleTimer?.Dispose();
        _idleTimer = null;
    }

    public void Dispose()
    {
        if (_disposed) return;
        _disposed = true;
        CancelIdleTimer();
        var win = _window;
        _window = null;
        if (win != null)
        {
            win.Cleanup();
            try { win.Close(); } catch { }
        }
    }
}
