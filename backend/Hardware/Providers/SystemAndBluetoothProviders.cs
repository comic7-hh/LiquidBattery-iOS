namespace LiquidBattery.Hardware.Providers;

/// <summary>
/// Reads native Windows Bluetooth LE / PnP DEVPKEY_Device_BatteryPlusCharging devices.
/// </summary>
public sealed class BluetoothPnpProvider : IBatteryProvider
{
    public string ProviderName => "Windows 蓝牙 / PnP";

    public Task<List<DeviceBatteryInfo>> ProbeAsync(IReadOnlyList<HidEndpointInfo> endpoints, CancellationToken ct)
    {
        var results = new List<DeviceBatteryInfo>();
        var seenNames = new HashSet<string>(StringComparer.OrdinalIgnoreCase);

        foreach (var (instanceId, rawName, level) in Win32Hid.EnumeratePnpBatteryDevices())
        {
            ct.ThrowIfCancellationRequested();

            // Only include Bluetooth / HID / Wireless peripherals (exclude internal ACPI laptop battery)
            if (instanceId.StartsWith("ACPI\\", StringComparison.OrdinalIgnoreCase)) continue;

            string cleanName = CleanBluetoothName(rawName);
            if (!seenNames.Add(cleanName)) continue;

            bool isHfp = instanceId.Contains("0000111E", StringComparison.OrdinalIgnoreCase);

            results.Add(new DeviceBatteryInfo
            {
                Id = $"bt:{cleanName.ToLowerInvariant().Replace(' ', '_')}",
                Name = cleanName,
                ModelSubtitle = isHfp ? "Bluetooth Audio (HFP)" : "Bluetooth LE (GATT)",
                Kind = GuessKind(cleanName, isHfp),
                Connection = "bluetooth",
                Protocol = isHfp ? "Bluetooth HFP" : "BLE GATT 0x180F",
                BatteryPercent = Math.Clamp((int)level, 0, 100),
                IsCharging = false,
                IsOnline = true,
                IsSleeping = false,
                Note = isHfp ? "蓝牙音频免提协议实时电量" : "蓝牙低功耗标准电量服务",
                LastUpdated = DateTimeOffset.UtcNow.ToUnixTimeMilliseconds()
            });
        }

        return Task.FromResult(results);
    }

    private static string CleanBluetoothName(string name)
    {
        var cleaned = name
            .Replace("Hands-Free AG Audio", "", StringComparison.OrdinalIgnoreCase)
            .Replace("Hands-Free AG", "", StringComparison.OrdinalIgnoreCase)
            .Replace("Hands-Free HF", "", StringComparison.OrdinalIgnoreCase)
            .Replace("Hands-Free", "", StringComparison.OrdinalIgnoreCase)
            .Replace("Avrcp Transport", "", StringComparison.OrdinalIgnoreCase)
            .Replace("Avrcp 传输", "", StringComparison.OrdinalIgnoreCase)
            .Replace("Stereo", "", StringComparison.OrdinalIgnoreCase)
            .Trim(' ', '-', '_');
        return string.IsNullOrWhiteSpace(cleaned) ? name.Trim() : cleaned;
    }

    private static string GuessKind(string name, bool isHfp = false)
    {
        if (name.Contains("Enco", StringComparison.OrdinalIgnoreCase) ||
            name.Contains("AirPods", StringComparison.OrdinalIgnoreCase) ||
            name.Contains("Buds", StringComparison.OrdinalIgnoreCase) ||
            name.Contains("Earbuds", StringComparison.OrdinalIgnoreCase) ||
            name.Contains("FreeBuds", StringComparison.OrdinalIgnoreCase) ||
            name.Contains("WF-", StringComparison.OrdinalIgnoreCase) ||
            name.Contains("TWS", StringComparison.OrdinalIgnoreCase))
            return "earbuds";

        if (name.Contains("Speaker", StringComparison.OrdinalIgnoreCase) ||
            name.Contains("HomePod", StringComparison.OrdinalIgnoreCase) ||
            name.Contains("Marshall", StringComparison.OrdinalIgnoreCase) ||
            name.Contains("JBL", StringComparison.OrdinalIgnoreCase) ||
            name.Contains("音箱", StringComparison.OrdinalIgnoreCase) ||
            name.Contains("音响", StringComparison.OrdinalIgnoreCase))
            return "speaker";

        if (name.Contains("Mic", StringComparison.OrdinalIgnoreCase) ||
            name.Contains("麦克风", StringComparison.OrdinalIgnoreCase))
            return "mic";

        if (isHfp) return "headset";

        if (name.Contains("OPPO", StringComparison.OrdinalIgnoreCase) ||
            name.Contains("Headset", StringComparison.OrdinalIgnoreCase) ||
            name.Contains("Headphone", StringComparison.OrdinalIgnoreCase) ||
            name.Contains("Sony", StringComparison.OrdinalIgnoreCase) ||
            name.Contains("Bose", StringComparison.OrdinalIgnoreCase) ||
            name.Contains("iKF", StringComparison.OrdinalIgnoreCase) ||
            name.Contains("WH-", StringComparison.OrdinalIgnoreCase) ||
            name.Contains("耳机", StringComparison.OrdinalIgnoreCase))
            return "headset";

        if (name.Contains("Mouse", StringComparison.OrdinalIgnoreCase) ||
            name.Contains("MX Master", StringComparison.OrdinalIgnoreCase) ||
            name.Contains("GPW", StringComparison.OrdinalIgnoreCase) ||
            name.Contains("ATK", StringComparison.OrdinalIgnoreCase) ||
            name.Contains("鼠标", StringComparison.OrdinalIgnoreCase))
            return "mouse";

        if (name.Contains("Keyboard", StringComparison.OrdinalIgnoreCase) ||
            name.Contains("AULA", StringComparison.OrdinalIgnoreCase) ||
            name.Contains("F87", StringComparison.OrdinalIgnoreCase) ||
            name.Contains("Keychron", StringComparison.OrdinalIgnoreCase) ||
            name.Contains("键盘", StringComparison.OrdinalIgnoreCase))
            return "keyboard";

        if (name.Contains("Controller", StringComparison.OrdinalIgnoreCase) ||
            name.Contains("Gamepad", StringComparison.OrdinalIgnoreCase) ||
            name.Contains("Xbox", StringComparison.OrdinalIgnoreCase) ||
            name.Contains("DualSense", StringComparison.OrdinalIgnoreCase) ||
            name.Contains("Flydigi", StringComparison.OrdinalIgnoreCase) ||
            name.Contains("Vader", StringComparison.OrdinalIgnoreCase) ||
            name.Contains("手柄", StringComparison.OrdinalIgnoreCase))
            return "gamepad";

        return "other";
    }
}

/// <summary>
/// Reads local laptop battery via Win32 GetSystemPowerStatus (optional in settings).
/// </summary>
public sealed class SystemBatteryProvider : IBatteryProvider
{
    public string ProviderName => "本机电池";

    public Task<List<DeviceBatteryInfo>> ProbeAsync(IReadOnlyList<HidEndpointInfo> endpoints, CancellationToken ct)
    {
        var results = new List<DeviceBatteryInfo>();
        if (Win32Hid.GetSystemPowerStatus(out var status))
        {
            // 128 = No system battery (desktop PC)
            if ((status.BatteryFlag & 128) == 0 && status.BatteryLifePercent <= 100)
            {
                bool charging = status.ACLineStatus == 1 && (status.BatteryFlag & 8) != 0;
                bool pluggedFull = status.ACLineStatus == 1 && status.BatteryLifePercent >= 99;
                results.Add(new DeviceBatteryInfo
                {
                    Id = "sys:laptop_battery",
                    Name = Environment.MachineName,
                    ModelSubtitle = "Windows 本机电池",
                    Kind = "laptop",
                    Connection = "internal",
                    Protocol = "ACPI Power",
                    BatteryPercent = status.BatteryLifePercent,
                    IsCharging = charging || pluggedFull,
                    IsOnline = true,
                    Note = status.ACLineStatus == 1 ? (pluggedFull ? "已接通电源并充满" : "正在接通电源充电") : "电池供电中",
                    LastUpdated = DateTimeOffset.UtcNow.ToUnixTimeMilliseconds()
                });
            }
        }
        return Task.FromResult(results);
    }
}
