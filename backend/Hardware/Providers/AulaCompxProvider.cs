using System.Collections.Concurrent;

namespace LiquidBattery.Hardware.Providers;

/// <summary>
/// AULA F87 Pro / F75 / F99 & CompX 2.4G keyboard receiver (VID 3554, PID FA09) provider.
/// Verified live packet: TX [13 4A 00.. 5D] -> RX [13 4A 01 00 02 <pct> <flag> .. <sum>].
/// </summary>
public sealed class AulaCompxProvider : IBatteryProvider
{
    public string ProviderName => "CompX / 狼蛛 2.4G";

    private const ushort CompxVid = 0x3554;
    private readonly ConcurrentDictionary<string, DeviceBatteryInfo> _cache = new();

    public async Task<List<DeviceBatteryInfo>> ProbeAsync(IReadOnlyList<HidEndpointInfo> endpoints, CancellationToken ct)
    {
        var results = new List<DeviceBatteryInfo>();

        var targets = endpoints
            .Where(e => e.VendorId == CompxVid && e.UsagePage == 0xFF02 && e.Usage == 0x0002 && e.OutputLength == 20 && e.InputLength == 20)
            .GroupBy(e => $"{e.VendorId:X4}:{e.ProductId:X4}")
            .Select(g => g.First())
            .ToList();

        foreach (var ep in targets)
        {
            ct.ThrowIfCancellationRequested();
            var info = await ProbeEndpointAsync(ep, ct);
            if (info != null) results.Add(info);
        }

        // Also detect wired USB-C mode for AULA keyboards (VID 0x258A) if 2.4G is not active
        if (results.Count == 0)
        {
            var wiredAula = endpoints.FirstOrDefault(e => e.VendorId == 0x258A && e.UsagePage >= 0xFF00);
            if (wiredAula != null)
            {
                results.Add(new DeviceBatteryInfo
                {
                    Id = $"aula:wired:{wiredAula.VendorId:X4}:{wiredAula.ProductId:X4}",
                    Name = "狼蛛 F87 Pro",
                    ModelSubtitle = "USB-C Wired Mode",
                    Kind = "keyboard",
                    Connection = "usbWired",
                    Protocol = "USB Wired HID",
                    BatteryPercent = null,
                    IsCharging = true,
                    IsOnline = true,
                    IsSleeping = false,
                    VendorId = $"{wiredAula.VendorId:X4}",
                    ProductId = $"{wiredAula.ProductId:X4}",
                    Note = "USB-C 有线供电/充电中（键盘固件仅在 2.4G 或蓝牙下回报百分比）",
                    LastUpdated = DateTimeOffset.UtcNow.ToUnixTimeMilliseconds()
                });
            }
        }

        return results;
    }

    private async Task<DeviceBatteryInfo?> ProbeEndpointAsync(HidEndpointInfo ep, CancellationToken ct)
    {
        string id = $"aula:{ep.VendorId:X4}:{ep.ProductId:X4}";

        using var ch = HidChannel.Open(ep);
        if (ch == null) return null;

        // Primary query: 0x13 0x4A (verified on live AULA F87 Pro 3554:FA09)
        var req4A = BuildFrame(0x13, 0x4A);
        var resp = await ch.ExchangeAsync(req4A, r => r.Length == 20 && r[0] == 0x13 && r[1] == 0x4A, 450, ct);

        if (resp != null && VerifyChecksum(resp))
        {
            bool rfOnline = resp[2] == 0x01;
            int rawPct = resp[5];
            byte flag = resp[6];
            bool charging = flag is 0x10 or 0x11 or 0x02;

            if (rfOnline && rawPct <= 100)
            {
                var info = new DeviceBatteryInfo
                {
                    Id = id,
                    Name = GuessKeyboardName(ep),
                    ModelSubtitle = "CompX 2.4G Receiver",
                    Kind = "keyboard",
                    Connection = "usb24g",
                    Protocol = "CompX 2.4G (0x13)",
                    BatteryPercent = Math.Clamp(rawPct, 0, 100),
                    IsCharging = charging,
                    IsOnline = true,
                    IsSleeping = false,
                    VendorId = $"{ep.VendorId:X4}",
                    ProductId = $"{ep.ProductId:X4}",
                    Note = charging ? "正在通过有线充电" : "2.4G 无线实时直读",
                    LastUpdated = DateTimeOffset.UtcNow.ToUnixTimeMilliseconds()
                };
                _cache[id] = info.Clone();
                return info;
            }
        }

        // Secondary fallback query: 0x13 0x04 -> responds with 0x13 0x0A ... [6]=pct
        var req04 = BuildFrame(0x13, 0x04);
        var resp0A = await ch.ExchangeAsync(req04, r => r.Length == 20 && r[0] == 0x13 && r[1] == 0x0A, 400, ct);
        if (resp0A != null && VerifyChecksum(resp0A) && resp0A[2] == 0x01 && resp0A[6] <= 100)
        {
            bool charging = resp0A[7] is 0x10 or 0x11 or 0x02;
            var info = new DeviceBatteryInfo
            {
                Id = id,
                Name = GuessKeyboardName(ep),
                ModelSubtitle = "CompX 2.4G Receiver",
                Kind = "keyboard",
                Connection = "usb24g",
                Protocol = "CompX 2.4G (0x0A)",
                BatteryPercent = Math.Clamp((int)resp0A[6], 0, 100),
                IsCharging = charging,
                IsOnline = true,
                IsSleeping = false,
                VendorId = $"{ep.VendorId:X4}",
                ProductId = $"{ep.ProductId:X4}",
                Note = "2.4G 无线实时直读",
                LastUpdated = DateTimeOffset.UtcNow.ToUnixTimeMilliseconds()
            };
            _cache[id] = info.Clone();
            return info;
        }

        // Keyboard receiver plugged in, keyboard sleeping or turned off
        if (_cache.TryGetValue(id, out var cached))
        {
            var clone = cached.Clone();
            clone.IsSleeping = true;
            clone.Note = "键盘休眠中 · 显示上次电量，按任意键唤醒";
            return clone;
        }

        return new DeviceBatteryInfo
        {
            Id = id,
            Name = GuessKeyboardName(ep),
            ModelSubtitle = "CompX 2.4G Receiver",
            Kind = "keyboard",
            Connection = "usb24g",
            Protocol = "CompX 2.4G",
            BatteryPercent = null,
            IsOnline = true,
            IsSleeping = true,
            VendorId = $"{ep.VendorId:X4}",
            ProductId = $"{ep.ProductId:X4}",
            Note = "键盘未唤醒 · 按任意键后自动读取",
            LastUpdated = DateTimeOffset.UtcNow.ToUnixTimeMilliseconds()
        };
    }

    private static byte[] BuildFrame(byte reportId, byte cmd)
    {
        var frame = new byte[20];
        frame[0] = reportId;
        frame[1] = cmd;
        int sum = 0;
        for (int i = 0; i < 19; i++) sum += frame[i];
        frame[19] = (byte)(sum & 0xFF);
        return frame;
    }

    private static bool VerifyChecksum(byte[] frame)
    {
        int sum = 0;
        for (int i = 0; i < 19; i++) sum += frame[i];
        return (byte)(sum & 0xFF) == frame[19];
    }

    private static string GuessKeyboardName(HidEndpointInfo ep)
    {
        if (ep.ProductId == 0xFA09) return "狼蛛 F87 Pro";
        return string.IsNullOrWhiteSpace(ep.Product) ? "CompX 2.4G 键盘" : ep.Product;
    }
}
