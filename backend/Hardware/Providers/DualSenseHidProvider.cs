namespace LiquidBattery.Hardware.Providers;

/// <summary>
/// Sony PlayStation DualSense (PS5 / Edge) and DualShock 4 (PS4) USB & Bluetooth HID battery provider.
/// Passively reads a single live HID input report frame without disturbing rumble or lightbar state.
/// </summary>
public sealed class DualSenseHidProvider : IBatteryProvider
{
    public string ProviderName => "Sony PlayStation HID";

    private const ushort SonyVid = 0x054C;

    private static readonly Dictionary<ushort, string> SupportedPids = new()
    {
        [0x0CE6] = "PS5 DualSense 手柄",
        [0x0DF2] = "PS5 DualSense Edge 手柄",
        [0x05C4] = "PS4 DualShock 4 手柄",
        [0x09CC] = "PS4 DualShock 4 V2 手柄",
        [0x0BA0] = "PS4 DualShock 4 2.4G 接收器",
    };

    public async Task<List<DeviceBatteryInfo>> ProbeAsync(IReadOnlyList<HidEndpointInfo> endpoints, CancellationToken ct)
    {
        var results = new List<DeviceBatteryInfo>();

        var sonyPads = endpoints
            .Where(e => e.VendorId == SonyVid && SupportedPids.ContainsKey(e.ProductId) && e.UsagePage == 0x0001 && e.Usage == 0x0005 && e.InputLength >= 64)
            .ToList();

        foreach (var ep in sonyPads)
        {
            ct.ThrowIfCancellationRequested();
            using var ch = HidChannel.Open(ep);
            if (ch == null) continue;

            var pkt = await ch.WaitPacketAsync(p => p.Length >= 64 && (p[0] == 0x01 || p[0] == 0x31 || p[0] == 0x11), 220, ct);
            if (pkt == null) continue;

            bool isDualSense = ep.ProductId is 0x0CE6 or 0x0DF2;
            bool isBluetooth = pkt[0] is 0x31 or 0x11 || ep.InputLength > 64;

            int pct;
            bool charging;

            if (isDualSense)
            {
                // DualSense USB report 0x01: battery at offset 53; BT report 0x31: battery at offset 54
                int idx = pkt[0] == 0x31 && pkt.Length > 54 ? 54 : 53;
                byte raw = pkt[idx];
                int nibble = raw & 0x0F;
                int status = (raw >> 4) & 0x0F;
                charging = status == 0x01;
                pct = status == 0x02 ? 100 : Math.Clamp(nibble * 10 + 5, 0, 100);
            }
            else
            {
                // DualShock 4 USB report 0x01: battery at offset 30; BT report 0x11: offset 32
                int idx = pkt[0] == 0x11 && pkt.Length > 32 ? 32 : 30;
                byte raw = pkt[idx];
                charging = (raw & 0x10) != 0;
                int maxScale = charging ? 11 : 10;
                pct = Math.Clamp((raw & 0x0F) * 100 / maxScale, 0, 100);
            }

            results.Add(new DeviceBatteryInfo
            {
                Id = $"sony:{ep.VendorId:X4}:{ep.ProductId:X4}:{ep.Path.GetHashCode():X}",
                Name = SupportedPids[ep.ProductId],
                ModelSubtitle = isBluetooth ? "PlayStation Bluetooth" : "PlayStation USB",
                Kind = "gamepad",
                Connection = ep.ProductId == 0x0BA0 ? "usb24g" : (isBluetooth ? "bluetooth" : "usbWired"),
                Protocol = isDualSense ? "DualSense HID" : "DualShock 4 HID",
                BatteryPercent = pct,
                IsCharging = charging,
                IsOnline = true,
                IsSleeping = false,
                VendorId = $"{ep.VendorId:X4}",
                ProductId = $"{ep.ProductId:X4}",
                Note = charging ? "正在充电" : "PlayStation 实时输入帧直读",
                LastUpdated = DateTimeOffset.UtcNow.ToUnixTimeMilliseconds()
            });
        }

        return results;
    }
}
