using System.Collections.Concurrent;

namespace LiquidBattery.Hardware.Providers;

/// <summary>
/// Razer wireless peripheral provider (Viper V2/V3 Pro, DeathAdder V3 Pro, Basilisk V3 Pro, Naga, BlackWidow, etc.).
/// Implements OpenRazer 90-byte USB Control Feature Report (Class 0x07, Cmd 0x80 GetBatteryLevel & Cmd 0x84 GetCharging).
/// </summary>
public sealed class RazerHidProvider : IBatteryProvider
{
    public string ProviderName => "Razer Wireless";

    private const ushort RazerVid = 0x1532;
    private readonly ConcurrentDictionary<string, DeviceBatteryInfo> _cache = new();

    private static readonly byte[] TransactionIds = { 0x1F, 0x3F, 0xFF };

    public async Task<List<DeviceBatteryInfo>> ProbeAsync(IReadOnlyList<HidEndpointInfo> endpoints, CancellationToken ct)
    {
        var results = new List<DeviceBatteryInfo>();

        var groups = endpoints
            .Where(e => e.VendorId == RazerVid && e.FeatureLength >= 90)
            .GroupBy(e => e.ProductId);

        foreach (var group in groups)
        {
            ct.ThrowIfCancellationRequested();
            var ep = group.OrderByDescending(e => e.UsagePage >= 0xFF00 || e.Usage == 0x0002).First();
            var info = await ProbeDeviceAsync(ep, ct);
            if (info != null) results.Add(info);
        }

        return results;
    }

    private async Task<DeviceBatteryInfo?> ProbeDeviceAsync(HidEndpointInfo ep, CancellationToken ct)
    {
        string id = $"razer:{ep.VendorId:X4}:{ep.ProductId:X4}";

        using var ch = HidChannel.Open(ep);
        if (ch == null) return null;

        int featLen = Math.Max(91, ep.FeatureLength);

        foreach (byte txId in TransactionIds)
        {
            var batResp = await QueryRazerFeatureAsync(ch, featLen, txId, cmdClass: 0x07, cmdId: 0x80, ct);
            if (batResp == null) continue;

            // Byte[1] is status (0x02 = success), Byte[9] is arg0, Byte[10] is arg1 (0..255 raw battery)
            byte rawLevel = batResp[10];
            if (rawLevel == 0 && batResp[9] == 0) continue;

            int pct = (int)Math.Clamp(Math.Round(rawLevel * 100.0 / 255.0), 1, 100);
            bool charging = false;

            var chgResp = await QueryRazerFeatureAsync(ch, featLen, txId, cmdClass: 0x07, cmdId: 0x84, ct);
            if (chgResp != null)
            {
                charging = chgResp[10] == 0x01;
            }

            bool isDockOrDongle = ep.Product.Contains("Dongle", StringComparison.OrdinalIgnoreCase) ||
                                  ep.Product.Contains("Receiver", StringComparison.OrdinalIgnoreCase) ||
                                  ep.Product.Contains("HyperSpeed", StringComparison.OrdinalIgnoreCase) ||
                                  ep.Product.Contains("HyperPolling", StringComparison.OrdinalIgnoreCase);

            string cleanName = string.IsNullOrWhiteSpace(ep.Product) ? $"Razer Device ({ep.ProductId:X4})" : ep.Product;

            var info = new DeviceBatteryInfo
            {
                Id = id,
                Name = cleanName,
                ModelSubtitle = isDockOrDongle ? "Razer HyperSpeed 2.4G" : "Razer USB Direct",
                Kind = GuessRazerKind(cleanName),
                Connection = isDockOrDongle ? "usb24g" : "usbWired",
                Protocol = "Razer HID (0x0780)",
                BatteryPercent = pct,
                IsCharging = charging,
                IsOnline = true,
                IsSleeping = false,
                VendorId = $"{ep.VendorId:X4}",
                ProductId = $"{ep.ProductId:X4}",
                Note = charging ? "正在充电" : "Razer 原生 90 字节控制协议直读",
                LastUpdated = DateTimeOffset.UtcNow.ToUnixTimeMilliseconds()
            };

            _cache[id] = info.Clone();
            return info;
        }

        if (_cache.TryGetValue(id, out var cached))
        {
            var clone = cached.Clone();
            clone.IsSleeping = true;
            clone.Note = "雷蛇外设休眠中 · 显示上次电量";
            return clone;
        }

        return null;
    }

    private static async Task<byte[]?> QueryRazerFeatureAsync(
        HidChannel ch, int featLen, byte txId, byte cmdClass, byte cmdId, CancellationToken ct)
    {
        // Standard 91-byte Windows HID Feature Buffer: [0]=ReportID(0x00), [1..90]=90-byte Razer report
        var buf = new byte[featLen];
        buf[0] = 0x00; // Report ID
        buf[1] = 0x00; // Status = New Command
        buf[2] = txId; // Transaction ID
        buf[6] = 0x02; // Data size = 2
        buf[7] = cmdClass;
        buf[8] = cmdId;

        byte crc = 0;
        for (int i = 3; i <= 88 && i < featLen - 2; i++) crc ^= buf[i];
        if (featLen >= 90) buf[89] = crc;

        if (!ch.TrySetFeature(buf)) return null;

        for (int attempt = 0; attempt < 3; attempt++)
        {
            await Task.Delay(25, ct);
            var rx = new byte[featLen];
            rx[0] = 0x00;
            if (!ch.TryGetFeature(rx)) continue;
            if (rx[1] == 0x02 && rx[7] == cmdClass && rx[8] == cmdId)
                return rx;
            if (rx[1] == 0x01) // Busy
                continue;
        }

        return null;
    }

    private static string GuessRazerKind(string name)
    {
        if (name.Contains("BlackWidow", StringComparison.OrdinalIgnoreCase) ||
            name.Contains("DeathStalker", StringComparison.OrdinalIgnoreCase) ||
            name.Contains("Huntsman", StringComparison.OrdinalIgnoreCase) ||
            name.Contains("Keyboard", StringComparison.OrdinalIgnoreCase))
            return "keyboard";

        if (name.Contains("BlackShark", StringComparison.OrdinalIgnoreCase) ||
            name.Contains("Kraken", StringComparison.OrdinalIgnoreCase) ||
            name.Contains("Barracuda", StringComparison.OrdinalIgnoreCase))
            return "headset";

        if (name.Contains("Wolverine", StringComparison.OrdinalIgnoreCase))
            return "gamepad";

        return "mouse";
    }
}
