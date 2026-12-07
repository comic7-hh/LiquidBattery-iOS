using System.IO;
using System.Text.Json;
using LiquidBattery.Bridge;
using LiquidBattery.Hardware.Providers;

namespace LiquidBattery.Hardware;

public sealed class BatteryMonitorService : IDisposable
{
    private static readonly string CacheFilePath = Path.Combine(
        Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),
        "LiquidBattery",
        "last_batteries.json");

    private static readonly JsonSerializerOptions CacheJsonOptions = new()
    {
        WriteIndented = true,
        PropertyNamingPolicy = JsonNamingPolicy.CamelCase
    };

    private readonly List<IBatteryProvider> _providers;
    private readonly SystemBatteryProvider _systemProvider = new();
    private readonly SemaphoreSlim _scanLock = new(1, 1);
    private readonly HashSet<string> _alertedLowDevices = new();
    private readonly Dictionary<string, DeviceBatteryInfo> _persistedCache;
    private System.Threading.Timer? _timer;
    private AppSettings _settings;
    private List<DeviceBatteryInfo> _latestDevices = new();
    private long _lastUpdated;

    public event Action<DeviceSnapshotPayload>? SnapshotUpdated;
    public event Action<DeviceBatteryInfo>? LowBatteryTriggered;

    public BatteryMonitorService(AppSettings settings)
    {
        _settings = settings;
        _persistedCache = LoadPersistedCache();
        _providers = new List<IBatteryProvider>
        {
            new LogitechHidppProvider(),
            new RazerHidProvider(),
            new AulaCompxProvider(),
            new AtkMouseProvider(),
            new FlydigiGamepadProvider(),
            new DualSenseHidProvider(),
            new BluetoothPnpProvider(),
        };
    }

    public void Start()
    {
        RestartTimer();
        _ = RefreshAsync();
    }

    public void UpdateSettings(AppSettings settings)
    {
        _settings = settings;
        RestartTimer();
        _ = RefreshAsync();
    }

    private void RestartTimer()
    {
        _timer?.Dispose();
        int seconds = Math.Clamp(_settings.RefreshIntervalSeconds, 5, 300);
        _timer = new System.Threading.Timer(_ => _ = RefreshAsync(), null, TimeSpan.FromSeconds(seconds), TimeSpan.FromSeconds(seconds));
    }

    public DeviceSnapshotPayload GetCurrentSnapshot() => new()
    {
        Devices = ApplyUserOverrides(_latestDevices),
        UpdatedAt = _lastUpdated == 0 ? DateTimeOffset.UtcNow.ToUnixTimeMilliseconds() : _lastUpdated,
        SystemDarkMode = SettingsStore.IsWindowsDarkMode(),
        Settings = _settings
    };

    public async Task<DeviceSnapshotPayload> RefreshAsync(CancellationToken ct = default)
    {
        if (!await _scanLock.WaitAsync(0, ct))
        {
            return GetCurrentSnapshot();
        }

        try
        {
            var allDevices = new List<DeviceBatteryInfo>();

            if (_settings.DemoMode)
            {
                allDevices.AddRange(BuildDemoDevices());
            }
            else
            {
                var endpoints = await Task.Run(Win32Hid.EnumerateHidEndpoints, ct);

                var tasks = _providers.Select(async provider =>
                {
                    using var pCts = CancellationTokenSource.CreateLinkedTokenSource(ct);
                    pCts.CancelAfter(TimeSpan.FromSeconds(4));
                    try
                    {
                        return await provider.ProbeAsync(endpoints, pCts.Token);
                    }
                    catch
                    {
                        return new List<DeviceBatteryInfo>();
                    }
                });

                var batches = await Task.WhenAll(tasks);
                foreach (var batch in batches)
                {
                    allDevices.AddRange(batch);
                }

                if (_settings.ShowSystemBattery)
                {
                    try
                    {
                        allDevices.AddRange(await _systemProvider.ProbeAsync(endpoints, ct));
                    }
                    catch { }
                }

                // Deduplicate Bluetooth entries if already handled by 2.4G vendor provider
                var existingNames = new HashSet<string>(
                    allDevices.Where(d => d.Connection != "bluetooth").Select(d => d.Name),
                    StringComparer.OrdinalIgnoreCase);

                allDevices = allDevices
                    .Where(d => d.Connection != "bluetooth" || !existingNames.Contains(d.Name))
                    .ToList();

                // Merge with persisted cache for sleeping devices & persist fresh readings
                bool cacheDirty = false;
                foreach (var d in allDevices)
                {
                    if (d.BatteryPercent.HasValue && !d.IsSleeping)
                    {
                        _persistedCache[d.Id] = d.Clone();
                        cacheDirty = true;
                    }
                    else if (!d.BatteryPercent.HasValue && d.IsSleeping && _persistedCache.TryGetValue(d.Id, out var prev))
                    {
                        d.BatteryPercent = prev.BatteryPercent;
                        d.VoltageMv ??= prev.VoltageMv;
                        d.ModelSubtitle ??= prev.ModelSubtitle;
                        d.Note = "休眠省电中 · 显示上次记录电量，操作设备后自动更新";
                    }
                }
                if (cacheDirty) SavePersistedCache();
            }

            _latestDevices = allDevices;
            _lastUpdated = DateTimeOffset.UtcNow.ToUnixTimeMilliseconds();

            var snapshot = GetCurrentSnapshot();
            CheckLowBatteryAlerts(snapshot.Devices);
            SnapshotUpdated?.Invoke(snapshot);
            return snapshot;
        }
        finally
        {
            _scanLock.Release();
        }
    }

    public Task<List<HidDeviceSnapshot>> InspectHidDevicesAsync()
    {
        return Task.Run(() =>
        {
            var eps = Win32Hid.EnumerateHidEndpoints();
            return eps
                .Where(e => e.VendorId != 0)
                .OrderBy(e => e.VendorId)
                .ThenBy(e => e.ProductId)
                .ThenBy(e => e.UsagePage)
                .Select(e => new HidDeviceSnapshot
                {
                    VendorId = $"{e.VendorId:X4}",
                    ProductId = $"{e.ProductId:X4}",
                    Manufacturer = string.IsNullOrWhiteSpace(e.Manufacturer) ? "—" : e.Manufacturer,
                    Product = string.IsNullOrWhiteSpace(e.Product) ? "HID Device" : e.Product,
                    UsagePage = $"0x{e.UsagePage:X4}",
                    Usage = $"0x{e.Usage:X4}",
                    InputLength = e.InputLength,
                    OutputLength = e.OutputLength,
                    FeatureLength = e.FeatureLength,
                    Path = e.Path,
                    MatchedProvider = MatchProviderLabel(e)
                })
                .ToList();
        });
    }

    private static string? MatchProviderLabel(HidEndpointInfo e)
    {
        if (e.VendorId == 0x046D && e.UsagePage == 0xFF00) return "Logitech HID++ 2.0";
        if (e.VendorId == 0x1532 && e.FeatureLength >= 90) return "Razer Wireless HID";
        if (e.VendorId == 0x3554 && e.UsagePage == 0xFF02) return "CompX / 狼蛛 2.4G";
        if (e.VendorId == 0x373B && e.UsagePage >= 0xFF00) return "ATK / VXE / VGN";
        if ((e.VendorId == 0x04B4 && e.ProductId == 0x2412) || e.VendorId == 0x37D7) return "Flydigi Vendor HID";
        if (e.VendorId == 0x054C) return "Sony PlayStation HID";
        if (e.VendorId == 0x045E && e.ProductId == 0x028E) return "XInput / 飞智 2.4G";
        return null;
    }

    private List<DeviceBatteryInfo> ApplyUserOverrides(List<DeviceBatteryInfo> devices)
    {
        var list = new List<DeviceBatteryInfo>(devices.Count);
        foreach (var d in devices)
        {
            var clone = d.Clone();
            clone.ImageKey ??= InferBuiltInImageKey(clone);
            if (_settings.CustomNames.TryGetValue(clone.Id, out var customName) && !string.IsNullOrWhiteSpace(customName))
            {
                clone.CustomName = customName;
            }
            if (_settings.CustomKinds.TryGetValue(clone.Id, out var customKind) && !string.IsNullOrWhiteSpace(customKind))
            {
                clone.Kind = customKind;
            }
            if (_settings.CustomImages.TryGetValue(clone.Id, out var customImg) && !string.IsNullOrWhiteSpace(customImg))
            {
                clone.CustomImage = customImg;
            }
            list.Add(clone);
        }
        return list;
    }

    private static string? InferBuiltInImageKey(DeviceBatteryInfo d)
    {
        string combined = $"{d.Name} {d.ModelSubtitle} {d.VendorId}:{d.ProductId}";
        if (combined.Contains("GPW", StringComparison.OrdinalIgnoreCase) ||
            combined.Contains("PRO X", StringComparison.OrdinalIgnoreCase) ||
            combined.Contains("046D:C547", StringComparison.OrdinalIgnoreCase))
            return "gpw2";

        if (combined.Contains("狼蛛", StringComparison.OrdinalIgnoreCase) ||
            combined.Contains("AULA", StringComparison.OrdinalIgnoreCase) ||
            combined.Contains("F87", StringComparison.OrdinalIgnoreCase) ||
            combined.Contains("3554:FA09", StringComparison.OrdinalIgnoreCase))
            return "aula_f87";

        if (combined.Contains("ATK", StringComparison.OrdinalIgnoreCase) ||
            combined.Contains("蜻蜓", StringComparison.OrdinalIgnoreCase) ||
            combined.Contains("A9", StringComparison.OrdinalIgnoreCase) ||
            combined.Contains("373B:", StringComparison.OrdinalIgnoreCase))
            return "atk_a9";

        if (combined.Contains("飞智", StringComparison.OrdinalIgnoreCase) ||
            combined.Contains("Flydigi", StringComparison.OrdinalIgnoreCase) ||
            combined.Contains("Vader", StringComparison.OrdinalIgnoreCase) ||
            combined.Contains("黑武士", StringComparison.OrdinalIgnoreCase))
            return "vader4";

        if (combined.Contains("Enco", StringComparison.OrdinalIgnoreCase) ||
            combined.Contains("OPPO", StringComparison.OrdinalIgnoreCase))
            return "enco_free4";

        return null;
    }

    private void CheckLowBatteryAlerts(List<DeviceBatteryInfo> devices)
    {
        if (!_settings.LowBatteryAlertEnabled) return;

        foreach (var d in devices)
        {
            if (!d.BatteryPercent.HasValue || d.IsCharging || d.IsSleeping)
            {
                _alertedLowDevices.Remove(d.Id);
                continue;
            }

            if (d.BatteryPercent.Value <= _settings.LowBatteryThreshold)
            {
                if (_alertedLowDevices.Add(d.Id))
                {
                    LowBatteryTriggered?.Invoke(d);
                }
            }
            else if (d.BatteryPercent.Value >= _settings.LowBatteryThreshold + 5)
            {
                _alertedLowDevices.Remove(d.Id);
            }
        }
    }

    private static List<DeviceBatteryInfo> BuildDemoDevices()
    {
        long now = DateTimeOffset.UtcNow.ToUnixTimeMilliseconds();
        return new List<DeviceBatteryInfo>
        {
            new()
            {
                Id = "demo:gpw2",
                Name = "罗技 GPW 2",
                ModelSubtitle = "PRO X Wireless",
                Kind = "mouse",
                Connection = "usb24g",
                Protocol = "HID++ 2.0 · Voltage",
                BatteryPercent = 82,
                IsCharging = false,
                VoltageMv = 4035,
                VendorId = "046D",
                ProductId = "C547",
                Note = "电芯电压 4035 mV · 演示数据",
                LastUpdated = now,
                IsDemo = true
            },
            new()
            {
                Id = "demo:aula_f87",
                Name = "狼蛛 F87 Pro",
                ModelSubtitle = "CompX 2.4G Receiver",
                Kind = "keyboard",
                Connection = "usb24g",
                Protocol = "CompX 2.4G (0x13)",
                BatteryPercent = 96,
                IsCharging = true,
                VendorId = "3554",
                ProductId = "FA09",
                Note = "正在通过 USB-C 充电 · 演示数据",
                LastUpdated = now,
                IsDemo = true
            },
            new()
            {
                Id = "demo:atk_a9",
                Name = "ATK 蜻蜓 A9 Plus",
                ModelSubtitle = "NearLink 2.4G Dongle",
                Kind = "mouse",
                Connection = "usb24g",
                Protocol = "ATK NearLink HID",
                BatteryPercent = 16,
                IsCharging = false,
                VoltageMv = 3665,
                VendorId = "373B",
                ProductId = "10C9",
                Note = "电量偏低 · 建议尽快充电 · 演示数据",
                LastUpdated = now,
                IsDemo = true
            },
            new()
            {
                Id = "demo:vader4",
                Name = "飞智黑武士 4 Pro",
                ModelSubtitle = "Flydigi VADER4 · 2.4G",
                Kind = "gamepad",
                Connection = "usb24g",
                Protocol = "Flydigi HID (0xFFA0)",
                BatteryPercent = 64,
                IsCharging = false,
                VendorId = "04B4",
                ProductId = "2412",
                Note = "2.4G 无线手柄直连 · 演示数据",
                LastUpdated = now,
                IsDemo = true
            },
            new()
            {
                Id = "demo:enco_free4",
                Name = "OPPO Enco Free4",
                ModelSubtitle = "Bluetooth Audio (HFP)",
                Kind = "headset",
                Connection = "bluetooth",
                Protocol = "Bluetooth HFP",
                BatteryPercent = 90,
                IsCharging = false,
                Note = "蓝牙音频实时电量 · 演示数据",
                LastUpdated = now,
                IsDemo = true
            }
        };
    }

    private static Dictionary<string, DeviceBatteryInfo> LoadPersistedCache()
    {
        try
        {
            if (File.Exists(CacheFilePath))
            {
                var json = File.ReadAllText(CacheFilePath);
                var dict = JsonSerializer.Deserialize<Dictionary<string, DeviceBatteryInfo>>(json, CacheJsonOptions);
                if (dict != null) return dict;
            }
        }
        catch { }
        return new Dictionary<string, DeviceBatteryInfo>();
    }

    private void SavePersistedCache()
    {
        try
        {
            Directory.CreateDirectory(Path.GetDirectoryName(CacheFilePath)!);
            File.WriteAllText(CacheFilePath, JsonSerializer.Serialize(_persistedCache, CacheJsonOptions));
        }
        catch { }
    }

    public void Dispose()
    {
        _timer?.Dispose();
        _scanLock.Dispose();
    }
}
