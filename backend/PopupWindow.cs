using System.IO;
using System.Windows;
using System.Windows.Interop;
using LiquidBattery.Bridge;
using LiquidBattery.Hardware;
using Microsoft.Web.WebView2.Core;
using Microsoft.Web.WebView2.Wpf;

namespace LiquidBattery;

/// <summary>
/// Pure GPU hardware-accelerated frameless Windows 11 DWM Acrylic + Rounded-Corner popup.
/// Uses native HWND WebView2 (zero WS_EX_LAYERED CPU readback) for locked 120/144Hz responsiveness.
/// </summary>
public sealed class PopupWindow : Window
{
    private const string FastBrowserArgs =
        "--disable-extensions " +
        "--disable-background-networking " +
        "--disable-sync " +
        "--disable-default-apps " +
        "--disable-component-update " +
        "--disable-backgrounding-occluded-windows " +
        "--disable-renderer-backgrounding " +
        "--disable-features=Translate,msEdgeLLM,SmartScreen,OptimizationHints,CalculateNativeWinOcclusion " +
        "--renderer-process-limit=1 " +
        "--no-first-run";

    private readonly WebView2 _webView;
    private readonly BatteryMonitorService _monitor;
    private readonly AppSettings _settings;
    private readonly BridgeHost _bridge;
    private readonly Action _onHiddenComplete;
    private readonly Action _onOpened;
    private readonly TaskCompletionSource<bool> _webAppReadyTcs = new(TaskCreationOptions.RunContinuationsAsynchronously);

    private IntPtr _hwnd;
    private bool _webReady;
    private bool _isOpen;
    private bool _isHiding;
    private bool _isSuspended;
    private bool _disposed;
    private DateTime _lastDeactivatedUtc = DateTime.MinValue;
    private System.Threading.Timer? _hideFallbackTimer;

    public bool IsOpen => _isOpen && !_isHiding;
    public DateTime LastDeactivatedUtc => _lastDeactivatedUtc;

    public PopupWindow(
        BatteryMonitorService monitor,
        AppSettings settings,
        Action onOpened,
        Action onHiddenComplete,
        Action onSettingsChanged,
        Action onQuit)
    {
        _monitor = monitor;
        _settings = settings;
        _onOpened = onOpened;
        _onHiddenComplete = onHiddenComplete;

        Title = "LiquidBattery";
        // Compact Apple iOS Batteries widget proportions with room for history chart & All Devices sheet
        Width = 324;
        Height = 458;

        Win11DwmHelper.ConfigureFramelessAcrylicFlyout(this, _settings.EffectiveDarkMode());

        _webView = new WebView2
        {
            DefaultBackgroundColor = System.Drawing.Color.Transparent
        };
        Content = _webView;

        _bridge = new BridgeHost(
            _monitor,
            _settings,
            PostMessageToWeb,
            () => _webAppReadyTcs.TrySetResult(true),
            CompleteHideOnUiThread,
            () =>
            {
                SyncDwmTheme();
                onSettingsChanged();
            },
            () => Dispatcher.BeginInvoke(onQuit));

        Deactivated += OnDeactivated;
        SourceInitialized += OnSourceInitialized;
    }

    private void OnSourceInitialized(object? sender, EventArgs e)
    {
        _hwnd = new WindowInteropHelper(this).Handle;
        Win11DwmHelper.ApplyHwndAcrylicAndRoundCorners(_hwnd, _settings.EffectiveDarkMode());
    }

    public void SyncDwmTheme()
    {
        Dispatcher.BeginInvoke(() =>
        {
            if (_hwnd != IntPtr.Zero)
            {
                Win11DwmHelper.UpdateDarkMode(_hwnd, _settings.EffectiveDarkMode());
            }
        });
    }

    public async Task InitializeAndWaitReadyAsync()
    {
        // Pre-initialize off-screen without stealing focus so first click opens in <10ms
        Left = -20000;
        Top = -20000;
        ShowActivated = false;
        Opacity = 0;
        Show();

        string userDataFolder = Path.Combine(
            Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),
            "LiquidBattery",
            "WebView2");

        var envOptions = new CoreWebView2EnvironmentOptions(FastBrowserArgs);
        var env = await CoreWebView2Environment.CreateAsync(null, userDataFolder, envOptions);
        await _webView.EnsureCoreWebView2Async(env);

        var core = _webView.CoreWebView2;
        core.Settings.AreDefaultContextMenusEnabled = false;
        core.Settings.AreDevToolsEnabled = SettingsStore.IsDevMode;
        core.Settings.IsStatusBarEnabled = false;
        core.Settings.IsZoomControlEnabled = false;
        core.Settings.IsPinchZoomEnabled = false;

        core.WebMessageReceived += async (_, args) =>
        {
            var json = args.TryGetWebMessageAsString();
            if (!string.IsNullOrEmpty(json))
            {
                await _bridge.HandleWebMessageAsync(json);
            }
        };

        string? devUrl = Environment.GetEnvironmentVariable("LIQUID_DEV_URL");
        if (!string.IsNullOrWhiteSpace(devUrl))
        {
            core.Navigate(devUrl);
        }
        else
        {
            string wwwroot = Path.Combine(AppContext.BaseDirectory, "wwwroot");
            if (Directory.Exists(wwwroot))
            {
                core.SetVirtualHostNameToFolderMapping(
                    "app.liquidbattery.local",
                    wwwroot,
                    CoreWebView2HostResourceAccessKind.Allow);
                core.Navigate("https://app.liquidbattery.local/index.html");
            }
        }

        _webReady = true;

        await Task.WhenAny(_webAppReadyTcs.Task, Task.Delay(1000));

        Hide();
        Opacity = 1;
        ShowActivated = true;
    }

    public void ShowAnimated()
    {
        if (_disposed) return;

        Dispatcher.Invoke(() =>
        {
            _hideFallbackTimer?.Dispose();
            _isHiding = false;
            _isOpen = true;

            if (_isSuspended && _webReady && _webView.CoreWebView2 != null)
            {
                try { _webView.CoreWebView2.Resume(); } catch { }
                _isSuspended = false;
            }

            if (_hwnd != IntPtr.Zero)
            {
                Win11DwmHelper.UpdateDarkMode(_hwnd, _settings.EffectiveDarkMode());
            }

            var (dipLeft, dipTop) = Win11DwmHelper.AnchorAboveTaskbarRight(this, Width, Height, marginRight: 12, marginBottom: 10);
            Left = dipLeft;
            Top = dipTop;

            // Push cached state immediately so UI renders on frame 0 without waiting for USB polling
            _bridge.PushSnapshot(_monitor.GetCurrentSnapshot());
            _bridge.PushPopupShow(null);

            Show();
            Activate();
            _webView.Focus();

            _onOpened();
            _ = _monitor.RefreshAsync();
        });
    }

    public void RequestAnimatedHide()
    {
        if (_disposed) return;

        Dispatcher.Invoke(() =>
        {
            if (!_isOpen || _isHiding) return;
            _isHiding = true;
            _bridge.PushPopupHide();

            _hideFallbackTimer?.Dispose();
            _hideFallbackTimer = new System.Threading.Timer(_ => CompleteHideOnUiThread(), null, 110, Timeout.Infinite);
        });
    }

    public async Task TrySuspendAsync()
    {
        if (_disposed || !_webReady || _isOpen || _isSuspended || _webView.CoreWebView2 == null)
            return;

        try
        {
            bool ok = await _webView.CoreWebView2.TrySuspendAsync();
            if (ok) _isSuspended = true;
        }
        catch
        {
        }
    }

    private void CompleteHideOnUiThread()
    {
        if (_disposed) return;

        Dispatcher.BeginInvoke(() =>
        {
            _hideFallbackTimer?.Dispose();
            if (!_isHiding && !_isOpen) return;
            _isHiding = false;
            _isOpen = false;
            Hide();
            _onHiddenComplete();
        });
    }

    private void OnDeactivated(object? sender, EventArgs e)
    {
        if (_isOpen && !_isHiding)
        {
            _lastDeactivatedUtc = DateTime.UtcNow;
            RequestAnimatedHide();
        }
    }

    private void PostMessageToWeb(string json)
    {
        if (_disposed) return;

        // CRITICAL: Dispatch synchronously when already on UI thread so ShowAnimated() delivers
        // stateUpdate + popupShow BEFORE Show() paints frame 0 — eliminating the blank-window flash!
        if (Dispatcher.CheckAccess())
        {
            if (!_disposed && _webReady && _webView.CoreWebView2 != null)
            {
                try
                {
                    _webView.CoreWebView2.PostWebMessageAsString(json);
                }
                catch { }
            }
            return;
        }

        Dispatcher.BeginInvoke(() =>
        {
            if (!_disposed && _webReady && _webView.CoreWebView2 != null)
            {
                try
                {
                    _webView.CoreWebView2.PostWebMessageAsString(json);
                }
                catch { }
            }
        });
    }

    public void Cleanup()
    {
        if (_disposed) return;
        _disposed = true;
        _hideFallbackTimer?.Dispose();
        _bridge.Dispose();
        Deactivated -= OnDeactivated;
        SourceInitialized -= OnSourceInitialized;
        try { _webView.Dispose(); } catch { }
        try { Content = null; } catch { }
    }
}
