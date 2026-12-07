using System.Collections.Concurrent;

namespace LiquidBattery.Hardware.Providers;

/// <summary>
/// ATK / VXE / VGN wireless mouse provider (including ATK Dragonfly A9 Plus: VID 373B, PIDs 10C9 / 1115 / 1216 / 1300 / 1085).
/// Supports both 17-byte CompX/Nordic HID frames (Report ID 0x08, Cmd 0x04, Checksum = 0x55 - sum)
/// and 64/65-byte NearLink BITMOUSE HID frames.
/// </summary>
public sealed class AtkMouseProvider : IBatteryProvider
{
    public string ProviderName => "ATK / VXE / VGN";

    private const ushort AtkVid = 0x373B;
    private readonly ConcurrentDictionary<string, DeviceBatteryInfo> _cache = new();

    private static readonly Dictionary<ushort, (string Name, string Connection)> KnownPids = new()
    {
        [0x10C9] = ("ATK 蜻蜓 A9 Plus", "usb24g"),
        [0x1115] = ("ATK 蜻蜓 A9 Plus", "usbWired"),
        [0x1216] = ("ATK 蜻蜓 A9 Plus", "usb24g"),
        [0x1300] = ("ATK 蜻蜓 A9 Plus", "usbWired"),
        [0x1085] = ("VXE / ATK 无线鼠标", "usb24g"),
    };

    public async Task<List<DeviceBatteryInfo>> ProbeAsync(IReadOnlyList<HidEndpointInfo> endpoints, CancellationToken ct)
    {
        var results = new List<DeviceBatteryInfo>();

        var grouped = endpoints
            .Where(e => e.VendorId == AtkVid && e.UsagePage >= 0xFF00 && e.OutputLength >= 17 && e.InputLength >= 17)
            .GroupBy(e => e.ProductId);

        foreach (var group in grouped)
        {
            ct.ThrowIfCancellationRequested();

            // Prefer standard vendor pages FF02 / FF05 / FF00, and prefer 17-byte or 64-byte endpoints
            var ordered = group
                .OrderByDescending(e => e.UsagePage is 0xFF02 or 0xFF05)
                .ThenBy(e => e.OutputLength == 17 ? 0 : (e.OutputLength is 64 or 65 ? 1 : 2))
                .ToList();

            DeviceBatteryInfo? info = null;
            foreach (var ep in ordered)
            {
                info = await TryProbeEndpointAsync(ep, ct);
                if (info != null && info.BatteryPercent.HasValue) break;
            }

            if (info != null)
            {
                results.Add(info);
            }
            else
            {
                var first = ordered[0];
                string id = $"atk:{first.VendorId:X4}:{first.ProductId:X4}";
                if (_cache.TryGetValue(id, out var cached))
                {
                    var clone = cached.Clone();
                    clone.IsSleeping = true;
                    clone.Note = "鼠标休眠中 · 显示上次电量，轻动鼠标自动刷新";
                    results.Add(clone);
                }
                else
                {
                    var (name, conn) = ResolveNameAndConn(first);
                    results.Add(new DeviceBatteryInfo
                    {
                        Id = id,
                        Name = name,
                        ModelSubtitle = $"ATK {first.VendorId:X4}:{first.ProductId:X4}",
                        Kind = "mouse",
                        Connection = conn,
                        Protocol = first.OutputLength >= 64 ? "ATK NearLink HID" : "ATK CompX 2.4G",
                        BatteryPercent = null,
                        IsOnline = true,
                        IsSleeping = true,
                        VendorId = $"{first.VendorId:X4}",
                        ProductId = $"{first.ProductId:X4}",
                        Note = "鼠标休眠中 · 轻动鼠标后刷新读取",
                        LastUpdated = DateTimeOffset.UtcNow.ToUnixTimeMilliseconds()
                    });
                }
            }
        }

        return results;
    }

    private async Task<DeviceBatteryInfo?> TryProbeEndpointAsync(HidEndpointInfo ep, CancellationToken ct)
    {
        using var ch = HidChannel.Open(ep);
        if (ch == null) return null;

        int len = ep.OutputLength;
        var req = new byte[len];
        req[0] = 0x08;
        req[1] = 0x04;

        // CompX / ATK checksum: (0x55 - sum(bytes[0..len-2])) & 0xFF
        int sum = 0;
        for (int i = 0; i < len - 1; i++) sum += req[i];
        req[len - 1] = (byte)((0x55 - sum) & 0xFF);

        var resp = await ch.ExchangeAsync(req, r =>
            r.Length >= 10 && (r[0] == 0x08 || r[0] == 0x09) && r[1] == 0x04, 420, ct);

        // Some ATK firmwares omit Report ID from checksum or use 17-byte checksum inside 65-byte frame
        if (resp == null && len >= 64)
        {
            var alt = new byte[len];
            alt[0] = 0x08;
            alt[1] = 0x04;
            alt[16] = 0x49; // 0x55 - 0x08 - 0x04 = 0x49
            resp = await ch.ExchangeAsync(alt, r =>
                r.Length >= 10 && (r[0] == 0x08 || r[0] == 0x09) && r[1] == 0x04, 420, ct);
        }

        // Feature report fallback (some drivers use SetFeature/GetFeature on 0x08)
        if (resp == null && ep.FeatureLength >= 17)
        {
            var feat = new byte[ep.FeatureLength];
            feat[0] = 0x08;
            feat[1] = 0x04;
            int fSum = 0;
            for (int i = 0; i < feat.Length - 1; i++) fSum += feat[i];
            feat[^1] = (byte)((0x55 - fSum) & 0xFF);
            if (ch.TrySetFeature(feat))
            {
                await Task.Delay(40, ct);
                var featIn = new byte[ep.FeatureLength];
                featIn[0] = 0x08;
                if (ch.TryGetFeature(featIn) && featIn[1] == 0x04)
                {
                    resp = featIn;
                }
            }
        }

        if (resp == null) return null;

        // Parse battery response: [5]=status(0x02/0x01 connected), [6]=percent(1..100), [7]=charging, [8..9]=mV
        int pct = resp[6];
        if (pct == 0 || pct > 100) return null;

        bool charging = resp[7] == 1;
        int rawMv = (resp[8] << 8) | resp[9];
        int? mv = rawMv is >= 2800 and <= 4400 ? rawMv : null;

        string id = $"atk:{ep.VendorId:X4}:{ep.ProductId:X4}";
        var (name, conn) = ResolveNameAndConn(ep);

        var info = new DeviceBatteryInfo
        {
            Id = id,
            Name = name,
            ModelSubtitle = string.IsNullOrWhiteSpace(ep.Product) ? "ATK 2.4G Wireless" : ep.Product,
            Kind = "mouse",
            Connection = conn,
            Protocol = len >= 64 ? "ATK NearLink HID" : "ATK CompX 2.4G",
            BatteryPercent = Math.Clamp(pct, 0, 100),
            IsCharging = charging,
            IsOnline = true,
            IsSleeping = false,
            VoltageMv = mv,
            VendorId = $"{ep.VendorId:X4}",
            ProductId = $"{ep.ProductId:X4}",
            Note = mv.HasValue ? $"电芯电压 {mv.Value} mV" : (charging ? "正在充电" : "2.4G 无线实时直读"),
            LastUpdated = DateTimeOffset.UtcNow.ToUnixTimeMilliseconds()
        };

        _cache[id] = info.Clone();
        return info;
    }

    private static (string Name, string Conn) ResolveNameAndConn(HidEndpointInfo ep)
    {
        if (KnownPids.TryGetValue(ep.ProductId, out var known))
            return known;

        string name = string.IsNullOrWhiteSpace(ep.Product) ? "ATK 无线鼠标" : ep.Product;
        string conn = ep.Product.Contains("Dongle", StringComparison.OrdinalIgnoreCase) ||
                      ep.Product.Contains("Receiver", StringComparison.OrdinalIgnoreCase) ||
                      ep.Product.Contains("2.4G", StringComparison.OrdinalIgnoreCase)
            ? "usb24g"
            : "usb24g";
        return (name, conn);
    }
}
