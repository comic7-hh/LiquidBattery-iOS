using System.Text.Json.Serialization;

namespace LiquidBattery.Hardware;

public sealed class DeviceBatteryInfo
{
    public required string Id { get; init; }
    public required string Name { get; set; }
    public string? ModelSubtitle { get; set; }
    public string? CustomName { get; set; }
    public string? ImageKey { get; set; }
    public string? CustomImage { get; set; }

    /// <summary>mouse | keyboard | gamepad | headset | laptop | other</summary>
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
    public int? VoltageMv { get; set; }
    public string? VendorId { get; set; }
    public string? ProductId { get; set; }
    public string? Note { get; set; }
    public long LastUpdated { get; set; } = DateTimeOffset.UtcNow.ToUnixTimeMilliseconds();
    public bool IsDemo { get; set; }

    public DeviceBatteryInfo Clone() => (DeviceBatteryInfo)MemberwiseClone();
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
    public required long UpdatedAt { get; init; }
    public required bool SystemDarkMode { get; init; }
    public required Bridge.AppSettings Settings { get; init; }
}
