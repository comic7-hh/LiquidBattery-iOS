using System.Collections.Concurrent;

namespace LiquidBattery.Hardware.Providers;

/// <summary>
/// Flydigi Vader 4 Pro (and generic XInput / Xbox gamepads) provider.
/// Supports:
///  1. Flydigi DInput / Space Station Vendor HID mode (VID 04B4 PID 2412, UsagePage 0xFFA0/0xFFEF) -> exact battery & charging.
///  2. XInput 2.4G mode (VID 045E PID 028E, e.g., Controller (Flydigi VADER4)) -> XInputGetState + XInputGetBatteryInformation.
/// </summary>
public sealed class FlydigiGamepadProvider : IBatteryProvider
{
    public string ProviderName => "Flydigi / XInput 手柄";

    private const ushort CypressFlydigiVid = 0x04B4;
    private const ushort FlydigiDInputPid = 0x2412;
    private const ushort FlydigiAltVid = 0x37D7;
    private readonly ConcurrentDictionary<string, DeviceBatteryInfo> _cache = new();

    public async Task<List<DeviceBatteryInfo>> ProbeAsync(IReadOnlyList<HidEndpointInfo> endpoints, CancellationToken ct)
    {
        var results = new List<DeviceBatteryInfo>();
        bool foundFlydigiDInput = false;

        // 1. Flydigi Vendor HID mode (DInput / Space Station interface)
        var flydigiVendor = endpoints
            .Where(e =>
                ((e.VendorId == CypressFlydigiVid && e.ProductId == FlydigiDInputPid) || e.VendorId == FlydigiAltVid) &&
                (e.UsagePage == 0xFFA0 || e.UsagePage == 0xFFEF || e.UsagePage == 0xFF00) &&
                (e.OutputLength >= 16 || e.FeatureLength >= 16))
            .OrderByDescending(e => e.UsagePage == 0xFFA0)
            .FirstOrDefault();

        if (flydigiVendor != null)
        {
            var dinputInfo = await ProbeFlydigiVendorAsync(flydigiVendor, ct);
            if (dinputInfo != null)
            {
                foundFlydigiDInput = true;
                results.Add(dinputInfo);
            }
        }

        // 2. XInput slots (covers Flydigi Vader 4 Pro in 2.4G XInput mode 045E:028E + Xbox controllers)
        var xinputHidHints = endpoints
            .Where(e => e.VendorId == 0x045E && e.ProductId == 0x028E)
            .Select(e => e.Product)
            .Where(p => !string.IsNullOrWhiteSpace(p))
            .ToList();

        bool hasFlydigiXInputHint = xinputHidHints.Any(p =>
            p.Contains("Flydigi", StringComparison.OrdinalIgnoreCase) ||
            p.Contains("VADER", StringComparison.OrdinalIgnoreCase));

        for (uint slot = 0; slot < 4; slot++)
        {
            uint stateRes = Win32Hid.XInputGetState(slot, out _);
            if (stateRes != 0) continue; // ERROR_DEVICE_NOT_CONNECTED

            // Avoid duplicate card if Vader 4 Pro is already reported via DInput Vendor HID
            if (foundFlydigiDInput && hasFlydigiXInputHint && slot == 0) continue;

            uint batRes = Win32Hid.XInputGetBatteryInformation(slot, 0, out var bat);

            bool isFlydigi = hasFlydigiXInputHint && slot == 0;
            string name = isFlydigi ? "飞智黑武士 4 Pro" : $"Xbox 手柄 #{slot + 1}";
            string subtitle = isFlydigi
                ? (xinputHidHints.FirstOrDefault() ?? "Flydigi VADER4 · XInput")
                : $"XInput Slot {slot + 1}";

            int? pct = null;
            bool charging = false;
            bool estimated = true;
            string note;

            if (batRes == 0)
            {
                // BatteryType: 0=Disconnected, 1=Wired, 2=Alkaline, 3=NiMH, 0xFF=Unknown
                // BatteryLevel: 0=Empty, 1=Low, 2=Medium, 3=Full
                pct = bat.BatteryLevel switch
                {
                    0 => 10,
                    1 => 30,
                    2 => 65,
                    3 => 100,
                    _ => null
                };

                if (bat.BatteryType == 1)
                {
                    if (isFlydigi)
                    {
                        note = "2.4G XInput 模式仅上报标准连接态 · 切 DInput 或蓝牙可读取精确电量";
                    }
                    else
                    {
                        charging = true;
                        note = "有线连接供电中";
                    }
                }
                else if (bat.BatteryType is 2 or 3)
                {
                    note = "XInput 4 档无线电量估算";
                }
                else
                {
                    note = "XInput 已连接";
                }
            }
            else
            {
                note = "XInput 已连接（驱动未回报电量）";
            }

            results.Add(new DeviceBatteryInfo
            {
                Id = isFlydigi ? "flydigi:vader4:xinput" : $"xinput:slot:{slot}",
                Name = name,
                ModelSubtitle = subtitle,
                Kind = "gamepad",
                Connection = isFlydigi ? "usb24g" : "xinput",
                Protocol = isFlydigi ? "XInput 2.4G" : "XInput",
                BatteryPercent = pct,
                IsCharging = charging,
                IsOnline = true,
                IsSleeping = false,
                IsEstimated = estimated,
                VendorId = "045E",
                ProductId = "028E",
                Note = note,
                LastUpdated = DateTimeOffset.UtcNow.ToUnixTimeMilliseconds()
            });
        }

        return results;
    }

    private async Task<DeviceBatteryInfo?> ProbeFlydigiVendorAsync(HidEndpointInfo ep, CancellationToken ct)
    {
        string id = $"flydigi:{ep.VendorId:X4}:{ep.ProductId:X4}";

        using var ch = HidChannel.Open(ep);
        if (ch == null) return null;

        int len = Math.Max(ep.OutputLength, 32);

        // Flydigi GET_INFO command frame: [0x05, 0xEC, ...] or [0x5A, 0xA5, 0x01, ...]
        byte[]? resp = null;

        var reqV2 = new byte[len];
        reqV2[0] = 0x05;
        reqV2[1] = 0xEC;
        resp = await ch.ExchangeAsync(reqV2, r =>
            r.Length >= 12 && ((r[0] == 0x05 && r[1] == 0xEC) || (r[0] == 0x5A && r[1] == 0xA5)), 400, ct);

        if (resp == null)
        {
            var reqA5 = new byte[len];
            reqA5[0] = 0x5A;
            reqA5[1] = 0xA5;
            reqA5[2] = 0x01;
            resp = await ch.ExchangeAsync(reqA5, r =>
                r.Length >= 12 && r[0] == 0x5A && r[1] == 0xA5 && (r[2] == 0x01 || r[2] == 0xEF), 400, ct);
        }

        if (resp != null)
        {
            // Parse Flydigi battery byte (index 11 in 5A A5 01 response, or byte 10/11 in 05 EC response)
            byte rawBat = (resp[0] == 0x5A && resp[1] == 0xA5) ? resp[11] : resp[10];
            int stateNibble = (rawBat >> 4) & 0x0F;
            int levelNibble = rawBat & 0x0F;

            // Some firmwares report direct 0..100, others report 0..5 band steps (20% per step)
            int pct = levelNibble <= 5 ? Math.Clamp(levelNibble * 20, 0, 100) : Math.Clamp((int)rawBat, 0, 100);
            bool charging = stateNibble == 1;
            bool full = stateNibble == 2;
            if (full) pct = 100;

            var info = new DeviceBatteryInfo
            {
                Id = id,
                Name = "飞智黑武士 4 Pro",
                ModelSubtitle = "Flydigi VADER4 · Vendor HID",
                Kind = "gamepad",
                Connection = "usb24g",
                Protocol = "Flydigi HID (0xFFA0)",
                BatteryPercent = pct,
                IsCharging = charging,
                IsOnline = true,
                IsSleeping = false,
                IsEstimated = levelNibble <= 5,
                VendorId = $"{ep.VendorId:X4}",
                ProductId = $"{ep.ProductId:X4}",
                Note = full ? "已充满" : (charging ? "充电中" : "飞智私有 HID 协议直读"),
                LastUpdated = DateTimeOffset.UtcNow.ToUnixTimeMilliseconds()
            };
            _cache[id] = info.Clone();
            return info;
        }

        if (_cache.TryGetValue(id, out var cached))
        {
            var clone = cached.Clone();
            clone.IsSleeping = true;
            clone.Note = "手柄休眠中 · 显示上次电量";
            return clone;
        }

        return null;
    }
}
