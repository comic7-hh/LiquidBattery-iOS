using System.Windows;
using LiquidBattery.Bridge;
using LiquidBattery.Hardware;

namespace LiquidBattery;

public sealed class LiquidBatteryApp : System.Windows.Application
{
    private const string ShowSignalName = "Local\\LiquidBatteryShowSignal";
    private static Mutex? _singleInstanceMutex;
    private EventWaitHandle? _showSignal;
    private CancellationTokenSource? _signalCts;
    private BatteryMonitorService? _monitor;
    private PopupHostController? _popupController;
    private TrayIconManager? _tray;

    [STAThread]
    public static void Main(string[] args)
    {
        if (args.Any(a => a.Equals("--probe-json", StringComparison.OrdinalIgnoreCase)))
        {
            var probeSettings = SettingsStore.Load();
            using var probeMonitor = new BatteryMonitorService(probeSettings);
            var snap = probeMonitor.RefreshAsync().GetAwaiter().GetResult();
            Console.WriteLine(System.Text.Json.JsonSerializer.Serialize(snap, new System.Text.Json.JsonSerializerOptions
            {
                WriteIndented = true,
                PropertyNamingPolicy = System.Text.Json.JsonNamingPolicy.CamelCase
            }));
            return;
        }

        bool createdNew;
        _singleInstanceMutex = new Mutex(true, "Local\\LiquidBatteryTraySingleInstance", out createdNew);
        if (!createdNew)
        {
            // Signal the running instance to pop up immediately when user double-clicks the exe again
            try
            {
                using var evt = EventWaitHandle.OpenExisting(ShowSignalName);
                evt.Set();
            }
            catch { }
            return;
        }

        try
        {
            var app = new LiquidBatteryApp
            {
                ShutdownMode = ShutdownMode.OnExplicitShutdown
            };
            app.Run();
        }
        finally
        {
            _singleInstanceMutex?.ReleaseMutex();
            _singleInstanceMutex?.Dispose();
        }
    }

    protected override async void OnStartup(StartupEventArgs e)
    {
        base.OnStartup(e);

        var settings = SettingsStore.Load();

        // Allow CLI flag to register auto-start cleanly during install/publish
        if (e.Args.Any(a => a.Equals("--enable-autostart", StringComparison.OrdinalIgnoreCase)))
        {
            settings.AutoStart = true;
            SettingsStore.Save(settings);
        }

        _monitor = new BatteryMonitorService(settings);
        _popupController = new PopupHostController(
            Dispatcher,
            _monitor,
            settings,
            onSettingsChanged: () => _tray?.SyncMenuState(),
            onQuit: ShutdownApp);

        _tray = new TrayIconManager(Dispatcher, _monitor, _popupController, settings, ShutdownApp);

        // Listen for second-launch signal so double-clicking LiquidBattery.exe wakes up the popup
        _showSignal = new EventWaitHandle(false, EventResetMode.AutoReset, ShowSignalName);
        _signalCts = new CancellationTokenSource();
        var token = _signalCts.Token;
        _ = Task.Run(() =>
        {
            var handles = new WaitHandle[] { _showSignal, token.WaitHandle };
            while (!token.IsCancellationRequested)
            {
                if (WaitHandle.WaitAny(handles) == 0)
                {
                    _ = _popupController.ShowAsync();
                }
            }
        });

        // Start background HID polling immediately with ZERO WebView2 processes created!
        _monitor.Start();

        bool silentLaunch = e.Args.Any(a => a.Equals("--silent", StringComparison.OrdinalIgnoreCase));
        if (!silentLaunch || e.Args.Any(a => a.Equals("--show", StringComparison.OrdinalIgnoreCase)))
        {
            await Task.Delay(120);
            await _popupController.ShowAsync();
        }
        else
        {
            // Pre-warm hidden window after 1.5s then suspend it so first click opens in <10ms!
            _ = Task.Run(async () =>
            {
                await Task.Delay(1500);
                if (!settings.LowMemoryAutoDispose)
                {
                    await _popupController.PrewarmInBackgroundAsync();
                }
                else
                {
                    MemoryTrimmer.TrimWorkingSet(aggressiveGc: true);
                }
            });
        }
    }

    private void ShutdownApp()
    {
        try { _signalCts?.Cancel(); } catch { }
        _showSignal?.Dispose();
        _signalCts?.Dispose();
        _tray?.Dispose();
        _monitor?.Dispose();
        _popupController?.Dispose();
        Shutdown();
    }
}
