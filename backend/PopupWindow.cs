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
/// Uses DWMWA_CLOAK atomic compositor hiding instead of Win32 SW_HIDE so WebView2's Chromium GPU
/// SwapChain stays permanently attached to DWM — guaranteeing ZERO blank frames on open and 0ms close.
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
    private bool _isSuspended;
    private bool _disposed;
    private DateTime _lastDeactivatedUtc = DateTime.MinValue;

    public bool IsOpen => _isOpen;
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
            () => HideInstant(yieldFocus: true),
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
        // Cloak BEFORE DWM composes the very first frame (EarTrumpet pattern)
        Win11DwmHelper.SetWindowCloaked(_hwnd, true);
        Win11DwmHelper.ApplyHwndAcrylicAndRoundCorners(_hwnd, _settings.EffectiveDarkMode());
    }

    public void SyncDwmTheme()
    {
        void Apply()
        {
            if (_hwnd != IntPtr.Zero)
            {
                Win11DwmHelper.UpdateDarkMode(_hwnd, _settings.EffectiveDarkMode());
            }
        }
        if (Dispatcher.CheckAccess()) Apply();
        else Dispatcher.BeginInvoke(Apply);
    }

    public async Task InitializeAndWaitReadyAsync()
    {
        // Pre-warm permanently visible at off-screen coordinates under DWMWA_CLOAK=1.
        // We NEVER call Hide() (SW_HIDE), so WebView2's GPU SwapChain stays hot forever!
        Left = -32000;
        Top = 0;
        ShowActivated = false;
        Topmost = false;
        Show();

        if (_hwnd != IntPtr.Zero)
        {
            Win11DwmHelper.SetWindowCloaked(_hwnd, true);
            Win11DwmHelper.SendToBottomNoActivate(_hwnd);
        }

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

        await Task.WhenAny(_webAppReadyTcs.Task, Task.Delay(1200));
        // Allow one brief raster commit so initial React content is already in GPU texture
        await Task.Delay(50);

        ShowActivated = true;
    }

    public void ShowAnimated()
    {
        if (_disposed) return;

        void Execute()
        {
            if (_disposed || _isOpen) return;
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

            // Position & push live snapshot WHILE STILL CLOAKED (completely invisible to user)
            var (dipLeft, dipTop) = Win11DwmHelper.AnchorAboveTaskbarRight(this, Width, Height, marginRight: 12, marginBottom: 10);
            Left = dipLeft;
            Top = dipTop;

            _bridge.PushSnapshot(_monitor.GetCurrentSnapshot());
            _bridge.PushPopupShow(null);

            Topmost = true;
            if (!IsVisible) Show();
            Win11DwmHelper.BringToTopmost(_hwnd);

            // Atomic DWM reveal: SwapChain is already populated -> ZERO blank frame!
            Win11DwmHelper.SetWindowCloaked(_hwnd, false);
            Win11DwmHelper.FocusWindow(_hwnd);
            Activate();
            _webView.Focus();

            _onOpened();
            _ = _monitor.RefreshAsync();
        }

        if (Dispatcher.CheckAccess()) Execute();
        else Dispatcher.Invoke(Execute);
    }

    public void HideInstant(bool yieldFocus = false)
    {
        if (_disposed) return;

        void Execute()
        {
            if (_disposed || !_isOpen) return;
            _isOpen = false;

            // 0ms atomic DWM cloak (EarTrumpet pattern) — window vanishes on the very next vsync
            Win11DwmHelper.SetWindowCloaked(_hwnd, true);
            Topmost = false;
            Win11DwmHelper.SendToBottomNoActivate(_hwnd);

            // Park off-screen so the cloaked HWND can never intercept mouse hit-testing
            Left = -32000;
            Top = 0;

            if (yieldFocus)
            {
                Win11DwmHelper.YieldFocusToShell();
            }

            _bridge.PushPopupHide();
            _onHiddenComplete();
        }

        if (Dispatcher.CheckAccess()) Execute();
        else Dispatcher.Invoke(Execute);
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
        catch { }
    }

    private void OnDeactivated(object? sender, EventArgs e)
    {
        if (_isOpen)
        {
            _lastDeactivatedUtc = DateTime.UtcNow;
            HideInstant(yieldFocus: false);
        }
    }

    private void PostMessageToWeb(string json)
    {
        if (_disposed) return;

        if (Dispatcher.CheckAccess())
        {
            if (!_disposed && _webReady && _webView.CoreWebView2 != null)
            {
                try { _webView.CoreWebView2.PostWebMessageAsString(json); } catch { }
            }
            return;
        }

        Dispatcher.BeginInvoke(() =>
        {
            if (!_disposed && _webReady && _webView.CoreWebView2 != null)
            {
                try { _webView.CoreWebView2.PostWebMessageAsString(json); } catch { }
            }
        });
    }

    public void Cleanup()
    {
        if (_disposed) return;
        _disposed = true;
        _bridge.Dispose();
        Deactivated -= OnDeactivated;
        SourceInitialized -= OnSourceInitialized;
        try { _webView.Dispose(); } catch { }
        try { Content = null; } catch { }
    }
}
