using System.Text.Json;
using LiquidBattery.Hardware;

namespace LiquidBattery.Bridge;

public sealed class BridgeHost : IDisposable
{
    private static readonly JsonSerializerOptions JsonOptions = new()
    {
        PropertyNamingPolicy = JsonNamingPolicy.CamelCase,
        PropertyNameCaseInsensitive = true
    };

    private readonly BatteryMonitorService _monitor;
    private readonly AppSettings _settings;
    private readonly Action<string> _postToWeb;
    private readonly Action _onWebAppReady;
    private readonly Action _onHideCompleted;
    private readonly Action _onSettingsChanged;
    private readonly Action _onQuitRequested;
    private bool _disposed;

    public BridgeHost(
        BatteryMonitorService monitor,
        AppSettings settings,
        Action<string> postToWeb,
        Action onWebAppReady,
        Action onHideCompleted,
        Action onSettingsChanged,
        Action onQuitRequested)
    {
        _monitor = monitor;
        _settings = settings;
        _postToWeb = postToWeb;
        _onWebAppReady = onWebAppReady;
        _onHideCompleted = onHideCompleted;
        _onSettingsChanged = onSettingsChanged;
        _onQuitRequested = onQuitRequested;

        _monitor.SnapshotUpdated += PushSnapshot;
        _monitor.NotificationTriggered += PushBatteryNotification;
    }

    public void PushSnapshot(DeviceSnapshotPayload snapshot)
    {
        if (_disposed) return;
        Send("stateUpdate", snapshot);
    }

    public void PushPopupShow(string? backdropDataUrl)
    {
        if (_disposed) return;
        Send("popupShow", new
        {
            backdrop = backdropDataUrl,
            systemDarkMode = SettingsStore.IsWindowsDarkMode(),
            timestamp = DateTimeOffset.UtcNow.ToUnixTimeMilliseconds()
        });
    }

    public void PushPopupHide()
    {
        if (_disposed) return;
        Send("popupHide", new { timestamp = DateTimeOffset.UtcNow.ToUnixTimeMilliseconds() });
    }

    public void PushBatteryNotification(BatteryNotificationEvent ev)
    {
        if (_disposed) return;
        Send("batteryNotification", ev);
    }

    public async Task HandleWebMessageAsync(string rawJson)
    {
        if (_disposed) return;

        try
        {
            using var doc = JsonDocument.Parse(rawJson);
            if (!doc.RootElement.TryGetProperty("type", out var typeProp)) return;
            string? type = typeProp.GetString();
            JsonElement payload = doc.RootElement.TryGetProperty("payload", out var p) ? p : default;

            switch (type)
            {
                case "ready":
                    PushSnapshot(_monitor.GetCurrentSnapshot());
                    _onWebAppReady();
                    _ = _monitor.RefreshAsync();
                    break;

                case "refresh":
                    await _monitor.RefreshAsync();
                    break;

                case "updateSettings":
                    ApplySettingsPatch(payload);
                    break;

                case "renameDevice":
                    HandleDeviceCustomize(payload);
                    break;

                case "hideDevice":
                    if (payload.ValueKind == JsonValueKind.Object &&
                        payload.TryGetProperty("id", out var hideId) &&
                        hideId.GetString() is string hId)
                    {
                        _monitor.SetDeviceHidden(hId, true);
                    }
                    break;

                case "restoreDevice":
                    if (payload.ValueKind == JsonValueKind.Object &&
                        payload.TryGetProperty("id", out var resId) &&
                        resId.GetString() is string rId)
                    {
                        _monitor.SetDeviceHidden(rId, false);
                    }
                    break;

                case "purgeDevice":
                    if (payload.ValueKind == JsonValueKind.Object &&
                        payload.TryGetProperty("id", out var purId) &&
                        purId.GetString() is string pId)
                    {
                        _monitor.PurgeDevice(pId);
                    }
                    break;

                case "getHistory":
                    if (payload.ValueKind == JsonValueKind.Object &&
                        payload.TryGetProperty("id", out var histId) &&
                        histId.GetString() is string dId)
                    {
                        var history = _monitor.GetDeviceHistory(dId);
                        Send("deviceHistory", history);
                    }
                    break;

                case "testSound":
                    if (payload.ValueKind == JsonValueKind.Object &&
                        payload.TryGetProperty("kind", out var sndKind) &&
                        sndKind.GetString() is string k)
                    {
                        _monitor.TriggerTestNotification(k);
                    }
                    break;

                case "inspectHid":
                    var hidList = await _monitor.InspectHidDevicesAsync();
                    Send("hidReport", hidList);
                    break;

                case "hideWindowDone":
                    _onHideCompleted();
                    break;

                case "requestHide":
                    PushPopupHide();
                    break;

                case "quitApp":
                    _onQuitRequested();
                    break;
            }
        }
        catch
        {
            // Ignore malformed bridge packets
        }
    }

    private void HandleDeviceCustomize(JsonElement payload)
    {
        if (payload.ValueKind != JsonValueKind.Object ||
            !payload.TryGetProperty("id", out var idEl) ||
            idEl.GetString() is not string devId)
            return;

        if (payload.TryGetProperty("name", out var nameEl))
        {
            string? name = nameEl.GetString();
            if (string.IsNullOrWhiteSpace(name))
                _settings.CustomNames.Remove(devId);
            else
                _settings.CustomNames[devId] = name.Trim();
        }

        if (payload.TryGetProperty("kind", out var kindEl) &&
            kindEl.GetString() is string kind &&
            !string.IsNullOrWhiteSpace(kind))
        {
            _settings.CustomKinds[devId] = kind;
        }

        if (payload.TryGetProperty("customImage", out var imgEl))
        {
            string? img = imgEl.GetString();
            if (string.IsNullOrWhiteSpace(img))
                _settings.CustomImages.Remove(devId);
            else
                _settings.CustomImages[devId] = img;
        }

        if (payload.TryGetProperty("customColor", out var colEl))
        {
            string? col = colEl.GetString();
            if (string.IsNullOrWhiteSpace(col))
                _settings.CustomColors.Remove(devId);
            else
                _settings.CustomColors[devId] = col.Trim();
        }

        if (payload.TryGetProperty("excludeFromTray", out var exclEl) &&
            exclEl.ValueKind is JsonValueKind.True or JsonValueKind.False)
        {
            if (exclEl.GetBoolean())
                _settings.TrayIgnoredDeviceIds.Add(devId);
            else
                _settings.TrayIgnoredDeviceIds.Remove(devId);
        }

        SettingsStore.Save(_settings);
        _onSettingsChanged();
        PushSnapshot(_monitor.GetCurrentSnapshot());
    }

    private void ApplySettingsPatch(JsonElement patch)
    {
        if (patch.ValueKind != JsonValueKind.Object) return;

        bool needRescan = false;

        if (patch.TryGetProperty("themeMode", out var tm) && tm.GetString() is string s1)
            _settings.ThemeMode = s1;
        if (patch.TryGetProperty("accentColor", out var ac) && ac.GetString() is string sAc && !string.IsNullOrWhiteSpace(sAc))
            _settings.AccentColor = sAc.Trim();
        if (patch.TryGetProperty("glassStyle", out var gs) && gs.GetString() is string s2)
            _settings.GlassStyle = s2;
        if (patch.TryGetProperty("viewMode", out var vm) && vm.GetString() is string s3)
            _settings.ViewMode = s3;
        if (patch.TryGetProperty("useRealDeviceImages", out var ur) && ur.ValueKind is JsonValueKind.True or JsonValueKind.False)
            _settings.UseRealDeviceImages = ur.GetBoolean();
        if (patch.TryGetProperty("refreshIntervalSeconds", out var ri) && ri.TryGetInt32(out int sec))
            _settings.RefreshIntervalSeconds = Math.Clamp(sec, 5, 300);
        if (patch.TryGetProperty("lowBatteryThreshold", out var lt) && lt.TryGetInt32(out int thr))
            _settings.LowBatteryThreshold = Math.Clamp(thr, 5, 50);
        if (patch.TryGetProperty("lowBatteryAlertEnabled", out var la) && la.ValueKind is JsonValueKind.True or JsonValueKind.False)
        {
            _settings.LowBatteryAlertEnabled = la.GetBoolean();
            _settings.NotifyLowOneHour = la.GetBoolean();
        }
        if (patch.TryGetProperty("notifyLowOneHour", out var nl) && nl.ValueKind is JsonValueKind.True or JsonValueKind.False)
        {
            _settings.NotifyLowOneHour = nl.GetBoolean();
            _settings.LowBatteryAlertEnabled = nl.GetBoolean();
        }
        if (patch.TryGetProperty("notifyChargeStart", out var nc) && nc.ValueKind is JsonValueKind.True or JsonValueKind.False)
            _settings.NotifyChargeStart = nc.GetBoolean();
        if (patch.TryGetProperty("notifyChargeFull", out var nf) && nf.ValueKind is JsonValueKind.True or JsonValueKind.False)
            _settings.NotifyChargeFull = nf.GetBoolean();
        if (patch.TryGetProperty("soundEnabled", out var se) && se.ValueKind is JsonValueKind.True or JsonValueKind.False)
            _settings.SoundEnabled = se.GetBoolean();
        if (patch.TryGetProperty("hoverPeekEnabled", out var hp) && hp.ValueKind is JsonValueKind.True or JsonValueKind.False)
            _settings.HoverPeekEnabled = hp.GetBoolean();
        if (patch.TryGetProperty("showSystemBattery", out var sb) && sb.ValueKind is JsonValueKind.True or JsonValueKind.False)
        {
            _settings.ShowSystemBattery = sb.GetBoolean();
            needRescan = true;
        }
        if (patch.TryGetProperty("demoMode", out var dm) && dm.ValueKind is JsonValueKind.True or JsonValueKind.False)
        {
            _settings.DemoMode = dm.GetBoolean();
            needRescan = true;
        }
        if (patch.TryGetProperty("autoStart", out var au) && au.ValueKind is JsonValueKind.True or JsonValueKind.False)
            _settings.AutoStart = au.GetBoolean();
        if (patch.TryGetProperty("globalHotkeyEnabled", out var gh) && gh.ValueKind is JsonValueKind.True or JsonValueKind.False)
            _settings.GlobalHotkeyEnabled = gh.GetBoolean();
        if (patch.TryGetProperty("lowMemoryAutoDispose", out var lm) && lm.ValueKind is JsonValueKind.True or JsonValueKind.False)
            _settings.LowMemoryAutoDispose = lm.GetBoolean();
        if (patch.TryGetProperty("liveDesktopRefraction", out var lr) && lr.ValueKind is JsonValueKind.True or JsonValueKind.False)
            _settings.LiveDesktopRefraction = lr.GetBoolean();

        SettingsStore.Save(_settings);
        _onSettingsChanged();

        if (needRescan)
        {
            _monitor.UpdateSettings(_settings);
        }
        else
        {
            PushSnapshot(_monitor.GetCurrentSnapshot());
        }
    }

    private void Send(string type, object? payload)
    {
        var json = JsonSerializer.Serialize(new { type, payload }, JsonOptions);
        _postToWeb(json);
    }

    public void Dispose()
    {
        if (_disposed) return;
        _disposed = true;
        _monitor.SnapshotUpdated -= PushSnapshot;
        _monitor.NotificationTriggered -= PushBatteryNotification;
    }
}
