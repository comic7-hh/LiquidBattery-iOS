using System.IO;
using System.Text.Json;

namespace LiquidBattery.Hardware;

/// <summary>
/// Lightweight ring-buffered time-series battery history store (no heavy SQLite dependency).
/// Computes active discharge rate (%/h), estimated full-charge endurance (hours), and remaining time (minutes)
/// while intelligently excluding long zero-drain deep-sleep gaps.
/// </summary>
public sealed class BatteryHistoryStore
{
    private static readonly string FilePath = Path.Combine(
        Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),
        "LiquidBattery",
        "battery_history.json");

    private static readonly JsonSerializerOptions JsonOptions = new()
    {
        WriteIndented = false,
        PropertyNamingPolicy = JsonNamingPolicy.CamelCase
    };

    private const int MaxPointsPerDevice = 720; // ~14 days of meaningful samples
    private const long MaxAgeSeconds = 14 * 24 * 3600;
    private const long PeriodicSampleSeconds = 15 * 60; // Record heartbeat every 15 min

    private readonly object _lock = new();
    private readonly Dictionary<string, List<BatteryHistoryPoint>> _series;
    private long _lastDiskSaveSec;

    public BatteryHistoryStore()
    {
        _series = Load();
    }

    public void RecordSample(DeviceBatteryInfo device)
    {
        if (device.IsDemo || !device.BatteryPercent.HasValue || device.IsSleeping)
            return;

        long now = DateTimeOffset.UtcNow.ToUnixTimeSeconds();
        int pct = Math.Clamp(device.BatteryPercent.Value, 0, 100);
        bool chg = device.IsCharging;

        lock (_lock)
        {
            if (!_series.TryGetValue(device.Id, out var list))
            {
                list = new List<BatteryHistoryPoint>();
                _series[device.Id] = list;
            }

            bool shouldAppend = list.Count == 0;
            if (!shouldAppend)
            {
                var last = list[^1];
                if (last.P != pct || last.C != chg || (now - last.T) >= PeriodicSampleSeconds)
                {
                    shouldAppend = true;
                }
            }

            if (shouldAppend)
            {
                list.Add(new BatteryHistoryPoint { T = now, P = pct, C = chg });

                // Prune older than 14 days and cap max points
                long cutoff = now - MaxAgeSeconds;
                while (list.Count > MaxPointsPerDevice || (list.Count > 2 && list[0].T < cutoff))
                {
                    list.RemoveAt(0);
                }

                if (now - _lastDiskSaveSec >= 30)
                {
                    SaveLocked();
                    _lastDiskSaveSec = now;
                }
            }
        }
    }

    public void EnrichEnduranceMetrics(DeviceBatteryInfo device)
    {
        if (device.IsDemo)
        {
            ApplyDemoEndurance(device);
            return;
        }

        lock (_lock)
        {
            if (!_series.TryGetValue(device.Id, out var list) || list.Count == 0)
            {
                device.HistoryPointCount = 0;
                return;
            }

            device.HistoryPointCount = list.Count;
            var (burnRate, fullHours, _) = ComputeStatsLocked(list);
            device.ActiveBurnRatePerHour = burnRate;
            device.EstimatedFullHours = fullHours;

            if (burnRate.HasValue && burnRate.Value > 0.05 && device.BatteryPercent.HasValue && !device.IsCharging)
            {
                double remainHours = device.BatteryPercent.Value / burnRate.Value;
                device.EstimatedRemainingMinutes = Math.Clamp((int)Math.Round(remainHours * 60.0), 1, 60 * 500);
            }
            else
            {
                device.EstimatedRemainingMinutes = null;
            }
        }
    }

    public DeviceHistoryPayload GetHistory(string deviceId, bool isDemo, int? currentPercent, bool isCharging)
    {
        if (isDemo)
        {
            return BuildDemoHistory(deviceId, currentPercent ?? 70, isCharging);
        }

        lock (_lock)
        {
            var list = _series.TryGetValue(deviceId, out var pts)
                ? pts.Select(p => new BatteryHistoryPoint { T = p.T, P = p.P, C = p.C }).ToList()
                : new List<BatteryHistoryPoint>();

            var (burnRate, fullHours, lastFull) = ComputeStatsLocked(list);
            int? remMin = null;
            if (burnRate.HasValue && burnRate.Value > 0.05 && currentPercent.HasValue && !isCharging)
            {
                remMin = Math.Clamp((int)Math.Round((currentPercent.Value / burnRate.Value) * 60.0), 1, 60 * 500);
            }

            return new DeviceHistoryPayload
            {
                DeviceId = deviceId,
                Points = list,
                EstimatedFullHours = fullHours,
                EstimatedRemainingMinutes = remMin,
                ActiveBurnRatePerHour = burnRate,
                LastFullChargeAt = lastFull
            };
        }
    }

    public void ClearDeviceHistory(string deviceId)
    {
        lock (_lock)
        {
            if (_series.Remove(deviceId))
            {
                SaveLocked();
            }
        }
    }

    public void Flush()
    {
        lock (_lock)
        {
            SaveLocked();
        }
    }

    private static (double? BurnRatePerHour, double? FullHours, long? LastFullAt) ComputeStatsLocked(List<BatteryHistoryPoint> pts)
    {
        if (pts.Count < 2) return (null, null, null);

        long? lastFullAt = null;
        for (int i = pts.Count - 1; i >= 0; i--)
        {
            if (pts[i].P >= 99)
            {
                lastFullAt = pts[i].T;
                break;
            }
        }

        // Accumulate active discharge segments only (ignore charging, sudden jumps, and long overnight zero-drain gaps > 45min)
        double totalDroppedPct = 0;
        double totalActiveHours = 0;

        // Focus primarily on recent 7 days of samples for fresher battery health modeling
        long now = pts[^1].T;
        long windowStart = now - 7 * 24 * 3600;

        for (int i = 1; i < pts.Count; i++)
        {
            var prev = pts[i - 1];
            var cur = pts[i];
            if (cur.T < windowStart) continue;
            if (prev.C || cur.C) continue; // Skip charging periods

            long dtSec = cur.T - prev.T;
            if (dtSec < 30) continue;

            int drop = prev.P - cur.P;
            if (drop < 0) continue; // Ignore upward calibration rebound

            // Skip long idle/sleep gaps (>45m with 0% drop, or >4h disconnected gap)
            if ((drop == 0 && dtSec > 45 * 60) || dtSec > 4 * 3600)
                continue;

            totalDroppedPct += drop;
            totalActiveHours += dtSec / 3600.0;
        }

        // Require at least 2% real battery drop over at least 5 minutes to avoid noisy guesses
        if (totalDroppedPct < 2.0 || totalActiveHours < (5.0 / 60.0))
        {
            return (null, null, lastFullAt);
        }

        double burnRate = totalDroppedPct / totalActiveHours; // % per hour
        if (burnRate < 0.1 || burnRate > 120.0)
        {
            return (null, null, lastFullAt);
        }

        double fullHours = Math.Round(Math.Clamp(100.0 / burnRate, 1.0, 500.0), 1);
        return (Math.Round(burnRate, 2), fullHours, lastFullAt);
    }

    private static void ApplyDemoEndurance(DeviceBatteryInfo d)
    {
        double full = d.Kind switch
        {
            "mouse" => d.Id.Contains("gpw") ? 72.0 : 58.0,
            "keyboard" => 96.0,
            "gamepad" => 16.0,
            "headset" => 8.5,
            _ => 24.0
        };
        double rate = 100.0 / full;
        d.EstimatedFullHours = full;
        d.ActiveBurnRatePerHour = Math.Round(rate, 2);
        d.HistoryPointCount = 24;
        if (!d.IsCharging && d.BatteryPercent.HasValue)
        {
            d.EstimatedRemainingMinutes = Math.Max(15, (int)Math.Round((d.BatteryPercent.Value / rate) * 60.0));
        }
    }

    private static DeviceHistoryPayload BuildDemoHistory(string deviceId, int currentPct, bool isCharging)
    {
        long now = DateTimeOffset.UtcNow.ToUnixTimeSeconds();
        var pts = new List<BatteryHistoryPoint>();
        double full = deviceId.Contains("gpw") ? 72.0 : deviceId.Contains("aula") ? 96.0 : deviceId.Contains("vader") ? 16.0 : 8.5;
        double rate = 100.0 / full;

        // Synthetic 24-hour realistic curve ending at currentPct
        for (int h = 24; h >= 0; h--)
        {
            long t = now - h * 3600;
            bool chg = isCharging && h <= 2;
            int p;
            if (isCharging && h <= 2)
            {
                p = Math.Clamp(currentPct - (2 - h) * 18, 25, 100);
            }
            else
            {
                p = Math.Clamp((int)Math.Round(currentPct + h * Math.Min(rate * 0.7, 2.2)), 5, 100);
            }
            pts.Add(new BatteryHistoryPoint { T = t, P = p, C = chg });
        }

        return new DeviceHistoryPayload
        {
            DeviceId = deviceId,
            Points = pts,
            EstimatedFullHours = full,
            EstimatedRemainingMinutes = isCharging ? null : (int)Math.Round((currentPct / rate) * 60.0),
            ActiveBurnRatePerHour = Math.Round(rate, 2),
            LastFullChargeAt = now - 14 * 3600
        };
    }

    private static Dictionary<string, List<BatteryHistoryPoint>> Load()
    {
        try
        {
            if (File.Exists(FilePath))
            {
                var json = File.ReadAllText(FilePath);
                var data = JsonSerializer.Deserialize<Dictionary<string, List<BatteryHistoryPoint>>>(json, JsonOptions);
                if (data != null) return data;
            }
        }
        catch { }
        return new Dictionary<string, List<BatteryHistoryPoint>>();
    }

    private void SaveLocked()
    {
        try
        {
            Directory.CreateDirectory(Path.GetDirectoryName(FilePath)!);
            File.WriteAllText(FilePath, JsonSerializer.Serialize(_series, JsonOptions));
        }
        catch { }
    }
}
