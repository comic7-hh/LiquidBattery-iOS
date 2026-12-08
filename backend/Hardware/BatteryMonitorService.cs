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
    private readonly BatteryHistoryStore _historyStore = new();
    private readonly SemaphoreSlim _scanLock = new(1, 1);

    private readonly Dictionary<string, DeviceBatteryInfo> _persistedCache;
    private readonly Dictionary<string, (bool WasCharging, int? LastPercent)> _prevObserved = new();
    private readonly Dictionary<string, DateTime> _notificationCooldowns = new();

    private System.Threading.Timer? _timer;
    private AppSettings _settings;
    private List<DeviceBatteryInfo> _latestDevices = new();
    private List<UnsupportedDeviceInfo> _latestUnsupported = new();
    private long _lastUpdated;

    public event Action<DeviceSnapshotPayload>? SnapshotUpdated;
    public event Action<BatteryNotificationEvent>? NotificationTriggered;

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

    public DeviceSnapshotPayload GetCurrentSnapshot()
    {
        var (visible, hidden) = BuildSplitDeviceLists(_latestDevices);
        return new DeviceSnapshotPayload
        {
            Devices = visible,
            HiddenDevices = hidden,
            UnsupportedDevices = _latestUnsupported.ToList(),
            UpdatedAt = _lastUpdated == 0 ? DateTimeOffset.UtcNow.ToUnixTimeMilliseconds() : _lastUpdated,
            SystemDarkMode = SettingsStore.IsWindowsDarkMode(),
            Settings = _settings
        };
    }

    public DeviceHistoryPayload GetDeviceHistory(string deviceId)
    {
        var dev = _latestDevices.FirstOrDefault(d => d.Id == deviceId)
                  ?? (_persistedCache.TryGetValue(deviceId, out var cached) ? cached : null);
        bool isDemo = dev?.IsDemo ?? deviceId.StartsWith("demo:", StringComparison.OrdinalIgnoreCase);
        return _historyStore.GetHistory(deviceId, isDemo, dev?.BatteryPercent, dev?.IsCharging ?? false);
    }

    public void SetDeviceHidden(string deviceId, bool hidden)
    {
        if (hidden)
            _settings.HiddenDeviceIds.Add(deviceId);
        else
            _settings.HiddenDeviceIds.Remove(deviceId);

        SettingsStore.Save(_settings);
        SnapshotUpdated?.Invoke(GetCurrentSnapshot());
    }

    public void PurgeDevice(string deviceId)
    {
        _settings.HiddenDeviceIds.Remove(deviceId);
        _settings.TrayIgnoredDeviceIds.Remove(deviceId);
        _settings.CustomNames.Remove(deviceId);
        _settings.CustomKinds.Remove(deviceId);
        _settings.CustomImages.Remove(deviceId);
        _settings.CustomColors.Remove(deviceId);
        _persistedCache.Remove(deviceId);
        _historyStore.ClearDeviceHistory(deviceId);

        SavePersistedCache();
        SettingsStore.Save(_settings);
        SnapshotUpdated?.Invoke(GetCurrentSnapshot());
    }

    public void TriggerTestNotification(string eventKind)
    {
        var sample = _latestDevices.FirstOrDefault() ?? BuildDemoDevices()[0];
        var clone = sample.Clone();
        string label = string.IsNullOrWhiteSpace(clone.CustomName) ? clone.Name : clone.CustomName!;

        BatteryNotificationEvent ev = eventKind switch
        {
            "charge_start" => new BatteryNotificationEvent
            {
                EventKind = "charge_start",
                Title = "开始充电",
                Message = $"{label} 已接入电源，当前电量 {clone.BatteryPercent ?? 68}%",
                Device = clone
            },
            "charge_full" => new BatteryNotificationEvent
            {
                EventKind = "charge_full",
                Title = "电量已充满",
                Message = $"{label} 已充电至 100%，可拔掉电源线",
                Device = clone
            },
            _ => new BatteryNotificationEvent
            {
                EventKind = "low_one_hour",
                Title = "预计约 1 小时后耗尽",
                Message = $"{label} 仅剩约 55 分钟可用电量，建议尽快充电",
                Device = clone
            }
        };

        NotificationTriggered?.Invoke(ev);
    }

    public async Task<DeviceSnapshotPayload> RefreshAsync(CancellationToken ct = default)
    {
        if (!await _scanLock.WaitAsync(0, ct))
        {
            return GetCurrentSnapshot();
        }

        try
        {
            var allDevices = new List<DeviceBatteryInfo>();
            List<UnsupportedDeviceInfo> unsupported;

            if (_settings.DemoMode)
            {
                allDevices.AddRange(BuildDemoDevices());
                unsupported = BuildDemoUnsupportedDevices();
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

                // Merge with persisted cache for sleeping devices & persist fresh readings + history samples
                bool cacheDirty = false;
                foreach (var d in allDevices)
                {
                    if (d.BatteryPercent.HasValue && !d.IsSleeping)
                    {
                        _historyStore.RecordSample(d);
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

                unsupported = await Task.Run(() => DiscoverUnsupportedDevices(endpoints, allDevices), ct);
            }

            _latestDevices = allDevices;
            _latestUnsupported = unsupported;
            _lastUpdated = DateTimeOffset.UtcNow.ToUnixTimeMilliseconds();

            var snapshot = GetCurrentSnapshot();
            EvaluateNotifications(snapshot.Devices);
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

    private static List<UnsupportedDeviceInfo> DiscoverUnsupportedDevices(
        IReadOnlyList<HidEndpointInfo> endpoints,
        IReadOnlyList<DeviceBatteryInfo> supportedDevices)
    {
        var results = new List<UnsupportedDeviceInfo>();

        var supportedVidPids = new HashSet<string>(
            supportedDevices
                .Where(d => !string.IsNullOrWhiteSpace(d.VendorId) && !string.IsNullOrWhiteSpace(d.ProductId))
                .Select(d => $"{d.VendorId}:{d.ProductId}"),
            StringComparer.OrdinalIgnoreCase);

        var supportedBtNames = new HashSet<string>(
            supportedDevices
                .Where(d => d.Connection == "bluetooth")
                .Select(d => d.Name),
            StringComparer.OrdinalIgnoreCase);

        // Internal laptop / motherboard VIDs to ignore
        var ignoredVids = new HashSet<ushort> { 0x0000, 0x8087, 0x04F3, 0x06CB, 0x1022, 0x0B05, 0x1462, 0x048D };

        // 1. Scan unclaimed USB/HID physical peripherals (only real HID#VID_ external paths)
        var hidGroups = endpoints
            .Where(e => e.VendorId != 0 &&
                        !ignoredVids.Contains(e.VendorId) &&
                        e.Path.Contains("vid_", StringComparison.OrdinalIgnoreCase))
            .GroupBy(e => (e.VendorId, e.ProductId));

        foreach (var group in hidGroups)
        {
            string vid = $"{group.Key.VendorId:X4}";
            string pid = $"{group.Key.ProductId:X4}";
            string vidPid = $"{vid}:{pid}";
            if (supportedVidPids.Contains(vidPid)) continue;

            // Check if this VID:PID is an actual interactive peripheral (mouse/keyboard/gamepad/audio/wireless dongle)
            bool hasMouse = group.Any(e => e.UsagePage == 0x0001 && e.Usage == 0x0002);
            bool hasKeyboard = group.Any(e => e.UsagePage == 0x0001 && e.Usage == 0x0006);
            bool hasGamepad = group.Any(e => e.UsagePage == 0x0001 && (e.Usage == 0x0004 || e.Usage == 0x0005));
            bool hasVendorPage = group.Any(e => e.UsagePage >= 0xFF00);

            string product = group.Select(e => e.Product).FirstOrDefault(s => !string.IsNullOrWhiteSpace(s)) ?? "";
            string mfg = group.Select(e => e.Manufacturer).FirstOrDefault(s => !string.IsNullOrWhiteSpace(s)) ?? "";
            string combined = $"{mfg} {product}";

            bool looksWireless =
                combined.Contains("2.4G", StringComparison.OrdinalIgnoreCase) ||
                combined.Contains("Wireless", StringComparison.OrdinalIgnoreCase) ||
                combined.Contains("Receiver", StringComparison.OrdinalIgnoreCase) ||
                combined.Contains("Dongle", StringComparison.OrdinalIgnoreCase) ||
                combined.Contains("Nano", StringComparison.OrdinalIgnoreCase) ||
                combined.Contains("无线", StringComparison.OrdinalIgnoreCase) ||
                combined.Contains("接收器", StringComparison.OrdinalIgnoreCase);

            if (!hasMouse && !hasKeyboard && !hasGamepad && !looksWireless)
                continue;

            // Skip virtual/internal Microsoft touchpads or generic system controls
            if (group.Key.VendorId == 0x045E && !looksWireless && !hasGamepad &&
                (combined.Contains("Touch", StringComparison.OrdinalIgnoreCase) || string.IsNullOrWhiteSpace(product)))
                continue;

            string displayName = !string.IsNullOrWhiteSpace(product)
                ? product
                : (!string.IsNullOrWhiteSpace(mfg) ? $"{mfg} USB 外设" : $"USB 外设 ({vidPid})");

            string category;
            string reason;
            if (looksWireless || (hasVendorPage && (hasMouse || hasKeyboard || hasGamepad)))
            {
                category = "unknown24g";
                reason = "发现 2.4G / 私有协议接收器，当前尚未适配该型号的私有电量报文";
            }
            else
            {
                category = "wired";
                reason = "标准 USB HID 有线外设，硬件未向系统暴露电池电量接口";
            }

            var sampleEp = group.FirstOrDefault(e => e.UsagePage >= 0xFF00) ?? group.First();
            results.Add(new UnsupportedDeviceInfo
            {
                Id = $"unsup:hid:{vidPid}",
                Name = displayName,
                Manufacturer = string.IsNullOrWhiteSpace(mfg) ? null : mfg,
                VendorId = vid,
                ProductId = pid,
                UsagePage = $"0x{sampleEp.UsagePage:X4}",
                Category = category,
                Reason = reason
            });
        }

        // 2. Scan currently connected Bluetooth devices that did not expose HFP / BLE GATT battery
        foreach (var bt in Win32Hid.EnumerateConnectedBluetoothDevices())
        {
            string cleanName = bt.Name
                .Replace("Hands-Free AG Audio", "", StringComparison.OrdinalIgnoreCase)
                .Replace("Hands-Free AG", "", StringComparison.OrdinalIgnoreCase)
                .Replace("Hands-Free", "", StringComparison.OrdinalIgnoreCase)
                .Replace("Stereo", "", StringComparison.OrdinalIgnoreCase)
                .Trim(' ', '-', '_');
            if (string.IsNullOrWhiteSpace(cleanName)) cleanName = bt.Name;

            bool alreadySupported = supportedBtNames.Any(sn =>
                sn.Equals(cleanName, StringComparison.OrdinalIgnoreCase) ||
                cleanName.Contains(sn, StringComparison.OrdinalIgnoreCase) ||
                sn.Contains(cleanName, StringComparison.OrdinalIgnoreCase));

            if (alreadySupported) continue;

            results.Add(new UnsupportedDeviceInfo
            {
                Id = $"unsup:bt:{bt.Mac}",
                Name = cleanName,
                Manufacturer = bt.IsBle ? "Bluetooth LE" : "Classic Bluetooth",
                VendorId = bt.Mac[..6],
                ProductId = bt.Mac[6..],
                UsagePage = bt.IsBle ? "BLE" : "BT",
                Category = "bluetooth",
                Reason = "蓝牙已连接，但设备未向 Windows 暴露标准 HFP 或 BLE 0x180F 电量服务"
            });
        }

        return results;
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

    private (List<DeviceBatteryInfo> Visible, List<DeviceBatteryInfo> Hidden) BuildSplitDeviceLists(List<DeviceBatteryInfo> devices)
    {
        var visible = new List<DeviceBatteryInfo>();
        var hidden = new List<DeviceBatteryInfo>();
        var seenIds = new HashSet<string>(StringComparer.OrdinalIgnoreCase);

        foreach (var d in devices)
        {
            seenIds.Add(d.Id);
            var enriched = ApplyUserOverridesSingle(d);
            if (enriched.IsHidden)
                hidden.Add(enriched);
            else
                visible.Add(enriched);
        }

        // Also surface previously-cached devices that the user hid, even if currently unplugged/offline,
        // so they can always be one-click restored or purged on the "All Devices" page.
        if (!_settings.DemoMode)
        {
            foreach (var hiddenId in _settings.HiddenDeviceIds)
            {
                if (seenIds.Contains(hiddenId)) continue;
                if (_persistedCache.TryGetValue(hiddenId, out var cached))
                {
                    var clone = ApplyUserOverridesSingle(cached);
                    clone.IsOnline = false;
                    clone.IsHidden = true;
                    hidden.Add(clone);
                }
            }
        }

        return (visible, hidden);
    }

    private DeviceBatteryInfo ApplyUserOverridesSingle(DeviceBatteryInfo d)
    {
        var clone = d.Clone();
        clone.ImageKey ??= InferBuiltInImageKey(clone);
        if (_settings.CustomNames.TryGetValue(clone.Id, out var customName) && !string.IsNullOrWhiteSpace(customName))
            clone.CustomName = customName;
        if (_settings.CustomKinds.TryGetValue(clone.Id, out var customKind) && !string.IsNullOrWhiteSpace(customKind))
            clone.Kind = customKind;
        if (_settings.CustomImages.TryGetValue(clone.Id, out var customImg) && !string.IsNullOrWhiteSpace(customImg))
            clone.CustomImage = customImg;
        if (_settings.CustomColors.TryGetValue(clone.Id, out var customCol) && !string.IsNullOrWhiteSpace(customCol))
            clone.CustomColor = customCol;

        clone.ExcludeFromTray = _settings.TrayIgnoredDeviceIds.Contains(clone.Id);
        clone.IsHidden = _settings.HiddenDeviceIds.Contains(clone.Id);
        _historyStore.EnrichEnduranceMetrics(clone);
        return clone;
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

    private void EvaluateNotifications(List<DeviceBatteryInfo> devices)
    {
        if (_settings.DemoMode) return;
        var now = DateTime.UtcNow;

        foreach (var d in devices)
        {
            if (!d.BatteryPercent.HasValue || d.IsSleeping) continue;

            string label = string.IsNullOrWhiteSpace(d.CustomName) ? d.Name : d.CustomName!;
            int pct = d.BatteryPercent.Value;

            if (_prevObserved.TryGetValue(d.Id, out var prev))
            {
                // 1. Charge Start notification
                if (_settings.NotifyChargeStart && !prev.WasCharging && d.IsCharging && pct < 100)
                {
                    if (CanNotify(d.Id, "charge_start", TimeSpan.FromMinutes(2), now))
                    {
                        NotificationTriggered?.Invoke(new BatteryNotificationEvent
                        {
                            EventKind = "charge_start",
                            Title = "开始充电",
                            Message = $"{label} 已接入电源，当前电量 {pct}%",
                            Device = d.Clone()
                        });
                    }
                }

                // 2. Charge Full notification (reached 100% from <100%)
                if (_settings.NotifyChargeFull && pct >= 100 &&
                    ((prev.LastPercent.HasValue && prev.LastPercent.Value < 100) || (prev.WasCharging && !d.IsCharging)))
                {
                    if (CanNotify(d.Id, "charge_full", TimeSpan.FromMinutes(10), now))
                    {
                        NotificationTriggered?.Invoke(new BatteryNotificationEvent
                        {
                            EventKind = "charge_full",
                            Title = "电量已充满",
                            Message = $"{label} 已充电至 100%，可拔掉电源线",
                            Device = d.Clone()
                        });
                    }
                }
            }

            // 3. Low battery (~1 hour remaining, fallback to LowBatteryThreshold when history is still learning)
            if ((_settings.NotifyLowOneHour || _settings.LowBatteryAlertEnabled) && !d.IsCharging)
            {
                bool isOneHourLow = d.EstimatedRemainingMinutes.HasValue && d.EstimatedRemainingMinutes.Value <= 65;
                bool isThresholdLow = !d.EstimatedRemainingMinutes.HasValue && pct <= _settings.LowBatteryThreshold;

                if (isOneHourLow || isThresholdLow)
                {
                    if (CanNotify(d.Id, "low_one_hour", TimeSpan.FromMinutes(20), now))
                    {
                        string title = isOneHourLow ? "预计约 1 小时后耗尽" : "外设电量偏低";
                        string msg = isOneHourLow
                            ? $"{label} 当前 {pct}%，预计仅剩约 {d.EstimatedRemainingMinutes} 分钟可用"
                            : $"{label} 当前仅剩 {pct}%，建议尽快充电";

                        NotificationTriggered?.Invoke(new BatteryNotificationEvent
                        {
                            EventKind = "low_one_hour",
                            Title = title,
                            Message = msg,
                            Device = d.Clone()
                        });
                    }
                }
                else if (pct >= _settings.LowBatteryThreshold + 5 && (!d.EstimatedRemainingMinutes.HasValue || d.EstimatedRemainingMinutes.Value >= 90))
                {
                    _notificationCooldowns.Remove($"{d.Id}:low_one_hour");
                }
            }
            else if (d.IsCharging)
            {
                _notificationCooldowns.Remove($"{d.Id}:low_one_hour");
            }

            _prevObserved[d.Id] = (d.IsCharging, pct);
        }
    }

    private bool CanNotify(string deviceId, string kind, TimeSpan cooldown, DateTime now)
    {
        string key = $"{deviceId}:{kind}";
        if (_notificationCooldowns.TryGetValue(key, out var last) && (now - last) < cooldown)
        {
            return false;
        }
        _notificationCooldowns[key] = now;
        return true;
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
                Kind = "earbuds",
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

    private static List<UnsupportedDeviceInfo> BuildDemoUnsupportedDevices() => new()
    {
        new()
        {
            Id = "unsup:demo:24g",
            Name = "2.4G Wireless Gaming Dongle",
            Manufacturer = "Generic RF",
            VendorId = "248A",
            ProductId = "8367",
            UsagePage = "0xFFA0",
            Category = "unknown24g",
            Reason = "发现 2.4G / 私有协议接收器，当前尚未适配该型号的私有电量报文"
        },
        new()
        {
            Id = "unsup:demo:wired",
            Name = "USB-C Wired Mechanical Keyboard",
            Manufacturer = "Standard HID",
            VendorId = "258A",
            ProductId = "010C",
            UsagePage = "0x0001",
            Category = "wired",
            Reason = "标准 USB HID 有线外设，硬件未向系统暴露电池电量接口"
        }
    };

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
        _historyStore.Flush();
        _scanLock.Dispose();
    }
}
