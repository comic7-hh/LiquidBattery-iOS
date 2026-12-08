namespace LiquidBattery.Hardware;

public sealed class DeviceBatteryInfo
{
    public required string Id { get; init; }
    public required string Name { get; set; }
    public string? ModelSubtitle { get; set; }
    public string? CustomName { get; set; }
    public string? ImageKey { get; set; }
    public string? CustomImage { get; set; }

    /// <summary>Optional custom hex color for ring/bar (null = auto battery semantic color)</summary>
    public string? CustomColor { get; set; }

    /// <summary>mouse | keyboard | gamepad | headset | earbuds | laptop | speaker | mic | other</summary>
    public required string Kind { get; set; }

    /// <summary>usb24g | usbWired | bluetooth | xinput | internal</summary>
    public required string Connection { get; set; }

    public required string Protocol { get; set; }

    /// <summary>0..100, null when unknown</summary>
    public int? BatteryPercent { get; set; }

    public bool IsCharging { get; set; }
    public bool IsOnline { get; set; } = true;
    public bool IsSleeping { get; set; }
    public bool IsEstimated { get; set; }
    public bool ExcludeFromTray { get; set; }
    public bool IsHidden { get; set; }
    public int? VoltageMv { get; set; }
    public string? VendorId { get; set; }
    public string? ProductId { get; set; }
    public string? Note { get; set; }
    public long LastUpdated { get; set; } = DateTimeOffset.UtcNow.ToUnixTimeMilliseconds();
    public bool IsDemo { get; set; }

    // Endurance & discharge telemetry computed by BatteryHistoryStore
    public double? EstimatedFullHours { get; set; }
    public int? EstimatedRemainingMinutes { get; set; }
    public double? ActiveBurnRatePerHour { get; set; }
    public int HistoryPointCount { get; set; }

    public DeviceBatteryInfo Clone() => (DeviceBatteryInfo)MemberwiseClone();
}

public sealed class UnsupportedDeviceInfo
{
    public required string Id { get; init; }
    public required string Name { get; init; }
    public string? Manufacturer { get; init; }
    public string? VendorId { get; init; }
    public string? ProductId { get; init; }
    public string? UsagePage { get; init; }
    /// <summary>unknown24g | wired | bluetooth | other</summary>
    public required string Category { get; init; }
    public required string Reason { get; init; }
}

public sealed class BatteryHistoryPoint
{
    /// <summary>Unix timestamp in seconds</summary>
    public long T { get; set; }
    /// <summary>Battery percentage 0..100</summary>
    public int P { get; set; }
    /// <summary>Charging flag</summary>
    public bool C { get; set; }
}

public sealed class DeviceHistoryPayload
{
    public required string DeviceId { get; init; }
    public required List<BatteryHistoryPoint> Points { get; init; }
    public double? EstimatedFullHours { get; init; }
    public int? EstimatedRemainingMinutes { get; init; }
    public double? ActiveBurnRatePerHour { get; init; }
    public long? LastFullChargeAt { get; init; }
}

public sealed class BatteryNotificationEvent
{
    /// <summary>low_one_hour | charge_start | charge_full</summary>
    public required string EventKind { get; init; }
    public required string Title { get; init; }
    public required string Message { get; init; }
    public required DeviceBatteryInfo Device { get; init; }
}

public sealed class HidDeviceSnapshot
{
    public required string VendorId { get; init; }
    public required string ProductId { get; init; }
    public required string Manufacturer { get; init; }
    public required string Product { get; init; }
    public required string UsagePage { get; init; }
    public required string Usage { get; init; }
    public int InputLength { get; init; }
    public int OutputLength { get; init; }
    public int FeatureLength { get; init; }
    public required string Path { get; init; }
    public string? MatchedProvider { get; set; }
}

public sealed class DeviceSnapshotPayload
{
    public required List<DeviceBatteryInfo> Devices { get; init; }
    public required List<DeviceBatteryInfo> HiddenDevices { get; init; }
    public required List<UnsupportedDeviceInfo> UnsupportedDevices { get; init; }
    public required long UpdatedAt { get; init; }
    public required bool SystemDarkMode { get; init; }
    public required Bridge.AppSettings Settings { get; init; }
}
