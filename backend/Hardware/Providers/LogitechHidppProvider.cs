using System.Collections.Concurrent;
using System.Text;

namespace LiquidBattery.Hardware.Providers;

/// <summary>
/// Logitech HID++ 2.0 provider (GPW2 / PRO X Superlight / Lightspeed / Bolt / Unifying).
/// Supports Feature 0x1004 (Unified Battery), 0x1001 (Battery Voltage + Li-Po curve), and 0x1000 (Battery Status).
/// </summary>
public sealed class LogitechHidppProvider : IBatteryProvider
{
    public string ProviderName => "Logitech HID++ 2.0";

    private const ushort LogiVid = 0x046D;
    private readonly ConcurrentDictionary<string, DeviceBatteryInfo> _cache = new();

    // Calibrated single-cell Li-Po discharge curve matching Logitech G-series wireless mice (3500mV..4186mV)
    private static readonly (int Mv, int Pct)[] LipoCurve =
    {
        (4186, 100), (4140, 95), (4095, 90), (4050, 85), (4005, 80),
        (3965, 75),  (3925, 70), (3890, 65), (3860, 60), (3830, 55),
        (3805, 50),  (3782, 45), (3760, 40), (3740, 35), (3720, 30),
        (3700, 25),  (3680, 20), (3655, 15), (3620, 10), (3570, 5),
        (3500, 0)
    };

    public async Task<List<DeviceBatteryInfo>> ProbeAsync(IReadOnlyList<HidEndpointInfo> endpoints, CancellationToken ct)
    {
        var results = new List<DeviceBatteryInfo>();

        // Prefer 20-byte Long Report (UsagePage 0xFF00, Usage 0x0002), fall back to 7-byte Short Report
        var logiCandidates = endpoints
            .Where(e => e.VendorId == LogiVid && e.UsagePage == 0xFF00 && (e.Usage == 0x0002 || e.Usage == 0x0001))
            .OrderByDescending(e => e.OutputLength >= 20)
            .GroupBy(e => $"{e.ProductId:X4}_{ExtractInterfaceKey(e.Path)}")
            .Select(g => g.First())
            .ToList();

        foreach (var ep in logiCandidates)
        {
            ct.ThrowIfCancellationRequested();
            var probed = await ProbeReceiverAsync(ep, ct);
            results.AddRange(probed);
        }

        return results;
    }

    private async Task<List<DeviceBatteryInfo>> ProbeReceiverAsync(HidEndpointInfo ep, CancellationToken ct)
    {
        var found = new List<DeviceBatteryInfo>();
        bool isLong = ep.OutputLength >= 20 && ep.InputLength >= 20;
        byte reportId = isLong ? (byte)0x11 : (byte)0x10;
        int pktLen = isLong ? 20 : 7;

        // Multi-device receivers (Unifying/Bolt) scan 1..6; Lightspeed dongles use 1; direct USB wired mice use 0xFF or 0x00.
        bool isReceiver = IsReceiverPid(ep.ProductId, ep.Product);
        byte[] indicesToTry = IsMultiDeviceReceiver(ep.ProductId)
            ? new byte[] { 1, 2, 3, 4, 5, 6 }
            : isReceiver
                ? new byte[] { 1 }
                : new byte[] { 0xFF, 0x00, 1 };

        using var ch = HidChannel.Open(ep);
        if (ch == null) return found;

        bool anyResponsive = false;

        foreach (byte devIdx in indicesToTry)
        {
            if (ct.IsCancellationRequested) break;

            var info = await QueryDeviceIndexAsync(ch, ep, devIdx, reportId, pktLen, ct);
            if (info != null)
            {
                anyResponsive = true;
                _cache[info.Id] = info.Clone();
                found.Add(info);
                if (!IsMultiDeviceReceiver(ep.ProductId)) break;
            }
        }

        if (!anyResponsive)
        {
            // Receiver is plugged in, mouse is likely in deep/light sleep.
            string fallbackId = $"logi:{ep.VendorId:X4}:{ep.ProductId:X4}:1";
            if (_cache.TryGetValue(fallbackId, out var cached))
            {
                var clone = cached.Clone();
                clone.IsSleeping = true;
                clone.IsOnline = true;
                clone.Note = "休眠省电中 · 显示上次电量，轻动鼠标自动刷新";
                found.Add(clone);
            }
            else
            {
                found.Add(new DeviceBatteryInfo
                {
                    Id = fallbackId,
                    Name = GuessFriendlyModel(ep.Product, ep.ProductId),
                    ModelSubtitle = "Lightspeed 2.4G",
                    Kind = "mouse",
                    Connection = "usb24g",
                    Protocol = "HID++ 2.0",
                    BatteryPercent = null,
                    IsCharging = false,
                    IsOnline = true,
                    IsSleeping = true,
                    VendorId = $"{ep.VendorId:X4}",
                    ProductId = $"{ep.ProductId:X4}",
                    Note = "鼠标当前休眠中 · 轻动鼠标后点击刷新即可读取",
                    LastUpdated = DateTimeOffset.UtcNow.ToUnixTimeMilliseconds()
                });
            }
        }

        return found;
    }

    private async Task<DeviceBatteryInfo?> QueryDeviceIndexAsync(
        HidChannel ch,
        HidEndpointInfo ep,
        byte devIdx,
        byte reportId,
        int pktLen,
        CancellationToken ct)
    {
        // Quick ping via Root (feature 0x0000, func 1)
        var ping = await SendHidppAsync(ch, reportId, pktLen, devIdx, 0x00, 0x1A, 0x00, 0x00, 0x5A, 220, ct);
        if (ping == null)
        {
            // Retry once in case device was waking from light sleep
            ping = await SendHidppAsync(ch, reportId, pktLen, devIdx, 0x00, 0x1A, 0x00, 0x00, 0x5A, 260, ct);
            if (ping == null || ping[2] == 0xFF) return null;
        }
        if (ping[2] == 0xFF) return null;

        string? hwName = await ReadDeviceNameAsync(ch, reportId, pktLen, devIdx, ct);

        int? pct = null;
        bool charging = false;
        int? voltageMv = null;
        bool estimated = false;
        string protoDetail = "HID++ 2.0";

        // 1. Try Unified Battery (0x1004)
        byte idx1004 = await LookupFeatureIndexAsync(ch, reportId, pktLen, devIdx, 0x1004, ct);
        if (idx1004 != 0)
        {
            var r = await SendHidppAsync(ch, reportId, pktLen, devIdx, idx1004, 0x1B, 0, 0, 0, 350, ct);
            if (r != null && r[2] == idx1004)
            {
                pct = Math.Clamp((int)r[4], 0, 100);
                byte status = r[6];
                charging = status is 1 or 2 or 3;
                protoDetail = "HID++ 2.0 · Unified";
            }
        }

        // 2. Try Battery Voltage (0x1001) - used by GPW / PRO X Superlight / G304 etc.
        if (pct == null)
        {
            byte idx1001 = await LookupFeatureIndexAsync(ch, reportId, pktLen, devIdx, 0x1001, ct);
            if (idx1001 != 0)
            {
                var r = await SendHidppAsync(ch, reportId, pktLen, devIdx, idx1001, 0x0B, 0, 0, 0, 350, ct);
                if (r != null && r[2] == idx1001)
                {
                    int mv = (r[4] << 8) | r[5];
                    byte flags = r[6];
                    if (mv is >= 2500 and <= 4500)
                    {
                        voltageMv = mv;
                        pct = VoltageToPercent(mv);
                        charging = (flags & 0x80) != 0;
                        estimated = true;
                        protoDetail = "HID++ 2.0 · Voltage";
                    }
                }
            }
        }

        // 3. Fallback: Battery Level Status (0x1000)
        if (pct == null)
        {
            byte idx1000 = await LookupFeatureIndexAsync(ch, reportId, pktLen, devIdx, 0x1000, ct);
            if (idx1000 != 0)
            {
                var r = await SendHidppAsync(ch, reportId, pktLen, devIdx, idx1000, 0x0B, 0, 0, 0, 350, ct);
                if (r != null && r[2] == idx1000)
                {
                    pct = Math.Clamp((int)r[4], 0, 100);
                    byte status = r[6];
                    charging = status is 1 or 2 or 3 or 4;
                    protoDetail = "HID++ 2.0 · Status";
                }
            }
        }

        string displayName = FormatLogiName(hwName, ep.Product, ep.ProductId);
        string kind = InferKind(hwName ?? ep.Product);
        string id = $"logi:{ep.VendorId:X4}:{ep.ProductId:X4}:{(devIdx == 0xFF ? 1 : devIdx)}";

        return new DeviceBatteryInfo
        {
            Id = id,
            Name = displayName,
            ModelSubtitle = hwName,
            Kind = kind,
            Connection = (devIdx == 0xFF || devIdx == 0x00 || !IsReceiverPid(ep.ProductId, ep.Product)) ? "usbWired" : "usb24g",
            Protocol = protoDetail,
            BatteryPercent = pct,
            IsCharging = charging,
            IsOnline = true,
            IsSleeping = false,
            IsEstimated = estimated,
            VoltageMv = voltageMv,
            VendorId = $"{ep.VendorId:X4}",
            ProductId = $"{ep.ProductId:X4}",
            Note = voltageMv.HasValue ? $"电芯电压 {voltageMv.Value} mV" : null,
            LastUpdated = DateTimeOffset.UtcNow.ToUnixTimeMilliseconds()
        };
    }

    private async Task<byte> LookupFeatureIndexAsync(
        HidChannel ch, byte reportId, int pktLen, byte devIdx, ushort featureId, CancellationToken ct)
    {
        var r = await SendHidppAsync(
            ch, reportId, pktLen, devIdx, 0x00, 0x0A,
            (byte)(featureId >> 8), (byte)(featureId & 0xFF), 0x00, 300, ct);

        if (r != null && r[2] == 0x00)
        {
            return r[4];
        }
        return 0;
    }

    private async Task<string?> ReadDeviceNameAsync(
        HidChannel ch, byte reportId, int pktLen, byte devIdx, CancellationToken ct)
    {
        byte nameIdx = await LookupFeatureIndexAsync(ch, reportId, pktLen, devIdx, 0x0005, ct);
        if (nameIdx == 0) return null;

        var lenResp = await SendHidppAsync(ch, reportId, pktLen, devIdx, nameIdx, 0x0C, 0, 0, 0, 280, ct);
        if (lenResp == null || lenResp[2] != nameIdx) return null;
        int totalLen = Math.Min((int)lenResp[4], 48);
        if (totalLen <= 0) return null;

        int chunkSize = pktLen - 4;
        var sb = new StringBuilder(totalLen);
        for (int offset = 0; offset < totalLen; offset += chunkSize)
        {
            var chunk = await SendHidppAsync(ch, reportId, pktLen, devIdx, nameIdx, 0x1C, (byte)offset, 0, 0, 280, ct);
            if (chunk == null || chunk[2] != nameIdx) break;
            int take = Math.Min(chunkSize, totalLen - offset);
            sb.Append(Encoding.ASCII.GetString(chunk, 4, take));
        }
        return sb.ToString().Trim('\0', ' ');
    }

    private static async Task<byte[]?> SendHidppAsync(
        HidChannel ch,
        byte reportId,
        int pktLen,
        byte devIdx,
        byte featIdx,
        byte funcAndSw,
        byte p0,
        byte p1,
        byte p2,
        int timeoutMs,
        CancellationToken ct)
    {
        var req = new byte[pktLen];
        req[0] = reportId;
        req[1] = devIdx;
        req[2] = featIdx;
        req[3] = funcAndSw;
        req[4] = p0;
        req[5] = p1;
        req[6] = p2;

        byte swId = (byte)(funcAndSw & 0x0F);

        return await ch.ExchangeAsync(req, resp =>
        {
            if (resp.Length < 7) return false;
            if (resp[0] != 0x11 && resp[0] != 0x10) return false;
            if (resp[1] != devIdx) return false;
            // Normal response matches feature + swId, or error response (0x8F / 0xFF)
            if (resp[2] == featIdx && (resp[3] & 0x0F) == swId) return true;
            if ((resp[2] == 0xFF || resp[2] == 0x8F) && resp[3] == featIdx && (resp[4] & 0x0F) == swId) return true;
            return false;
        }, timeoutMs, ct);
    }

    private static int VoltageToPercent(int mv)
    {
        if (mv >= LipoCurve[0].Mv) return 100;
        if (mv <= LipoCurve[^1].Mv) return 0;

        for (int i = 0; i < LipoCurve.Length - 1; i++)
        {
            var hi = LipoCurve[i];
            var lo = LipoCurve[i + 1];
            if (mv <= hi.Mv && mv >= lo.Mv)
            {
                double t = (double)(mv - lo.Mv) / (hi.Mv - lo.Mv);
                return (int)Math.Round(lo.Pct + t * (hi.Pct - lo.Pct));
            }
        }
        return 50;
    }

    private static bool IsMultiDeviceReceiver(ushort pid) =>
        pid is 0xC52B or 0xC532 or 0xC548; // Unifying / Bolt

    private static bool IsReceiverPid(ushort pid, string prod) =>
        (pid >= 0xC500 && pid <= 0xC5FF) ||
        prod.Contains("Receiver", StringComparison.OrdinalIgnoreCase);

    private static string ExtractInterfaceKey(string path)
    {
        int idx = path.IndexOf("&mi_", StringComparison.OrdinalIgnoreCase);
        return idx > 0 ? path[..idx] : path;
    }

    private static string GuessFriendlyModel(string prod, ushort pid)
    {
        if (pid == 0xC547) return "罗技 GPW 2 (PRO X Wireless)";
        if (!string.IsNullOrWhiteSpace(prod) && !prod.Equals("USB Receiver", StringComparison.OrdinalIgnoreCase))
            return $"罗技 {prod}";
        return "罗技 Lightspeed 鼠标";
    }

    private static string FormatLogiName(string? hwName, string usbProd, ushort pid)
    {
        if (!string.IsNullOrWhiteSpace(hwName))
        {
            if (hwName.Contains("PRO X", StringComparison.OrdinalIgnoreCase))
                return "罗技 GPW 2";
            return hwName;
        }
        return GuessFriendlyModel(usbProd, pid);
    }

    private static string InferKind(string text)
    {
        if (text.Contains("Keyboard", StringComparison.OrdinalIgnoreCase) ||
            text.Contains("G915", StringComparison.OrdinalIgnoreCase) ||
            text.Contains("MX Keys", StringComparison.OrdinalIgnoreCase))
            return "keyboard";
        if (text.Contains("Headset", StringComparison.OrdinalIgnoreCase) ||
            text.Contains("G733", StringComparison.OrdinalIgnoreCase))
            return "headset";
        return "mouse";
    }
}
