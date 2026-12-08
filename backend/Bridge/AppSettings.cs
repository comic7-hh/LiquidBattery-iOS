using System.IO;
using System.Text.Json;
using Microsoft.Win32;

namespace LiquidBattery.Bridge;

public sealed class AppSettings
{
    /// <summary>system | light | dark</summary>
    public string ThemeMode { get; set; } = "system";

    /// <summary>Global UI accent color hex (Apple palette or custom hex)</summary>
    public string AccentColor { get; set; } = "#0A84FF";

    /// <summary>liquid-glass | classic-frost</summary>
    public string GlassStyle { get; set; } = "liquid-glass";

    /// <summary>grid | list</summary>
    public string ViewMode { get; set; } = "grid";

    /// <summary>Show realistic product photos instead of minimal SF line icons</summary>
    public bool UseRealDeviceImages { get; set; } = true;

    public int RefreshIntervalSeconds { get; set; } = 30;
    public int LowBatteryThreshold { get; set; } = 20;
    public bool LowBatteryAlertEnabled { get; set; } = true;
    public bool NotifyLowOneHour { get; set; } = true;
    public bool NotifyChargeStart { get; set; } = true;
    public bool NotifyChargeFull { get; set; } = true;
    public bool SoundEnabled { get; set; } = true;
    public bool HoverPeekEnabled { get; set; } = true;
    public bool ShowSystemBattery { get; set; } = false;
    public bool DemoMode { get; set; } = false;

    /// <summary>Auto-launch silently to system tray at Windows logon</summary>
    public bool AutoStart { get; set; } = true;

    /// <summary>Global hotkey Alt+Shift+B to toggle battery popup anywhere</summary>
    public bool GlobalHotkeyEnabled { get; set; } = true;

    /// <summary>When false (default), stays hot in RAM for instant popup</summary>
    public bool LowMemoryAutoDispose { get; set; } = false;

    public int IdleDisposeSeconds { get; set; } = 600;
    public bool LiveDesktopRefraction { get; set; } = true;

    public Dictionary<string, string> CustomNames { get; set; } = new();
    public Dictionary<string, string> CustomKinds { get; set; } = new();
    public Dictionary<string, string> CustomImages { get; set; } = new();
    public Dictionary<string, string> CustomColors { get; set; } = new();
    public HashSet<string> HiddenDeviceIds { get; set; } = new();
    public HashSet<string> TrayIgnoredDeviceIds { get; set; } = new();

    public bool EffectiveDarkMode()
    {
        if (ThemeMode.Equals("dark", StringComparison.OrdinalIgnoreCase)) return true;
        if (ThemeMode.Equals("light", StringComparison.OrdinalIgnoreCase)) return false;
        return SettingsStore.IsWindowsDarkMode();
    }
}

public static class SettingsStore
{
    private static readonly string FolderPath = Path.Combine(
        Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),
        "LiquidBattery");

    private static readonly string FilePath = Path.Combine(FolderPath, "settings.json");

    private static readonly JsonSerializerOptions JsonOptions = new()
    {
        WriteIndented = true,
        PropertyNamingPolicy = JsonNamingPolicy.CamelCase,
    };

    private const string RunRegistryPath = @"Software\Microsoft\Windows\CurrentVersion\Run";
    private const string AppRunKeyName = "LiquidBatteryTray";

    public static bool IsDevMode => !string.IsNullOrWhiteSpace(Environment.GetEnvironmentVariable("LIQUID_DEV_URL"));

    public static AppSettings Load()
    {
        try
        {
            if (File.Exists(FilePath))
            {
                var json = File.ReadAllText(FilePath);
                var settings = JsonSerializer.Deserialize<AppSettings>(json, JsonOptions);
                if (settings != null)
                {
                    settings.AutoStart = IsAutoStartEnabled();
                    settings.IdleDisposeSeconds = Math.Clamp(settings.IdleDisposeSeconds, 60, 3600);
                    if (string.IsNullOrWhiteSpace(settings.AccentColor)) settings.AccentColor = "#0A84FF";
                    settings.CustomNames ??= new();
                    settings.CustomKinds ??= new();
                    settings.CustomImages ??= new();
                    settings.CustomColors ??= new();
                    settings.HiddenDeviceIds ??= new();
                    settings.TrayIgnoredDeviceIds ??= new();
                    return settings;
                }
            }
        }
        catch
        {
        }

        var defaults = new AppSettings { AutoStart = true };
        if (!IsDevMode)
        {
            Save(defaults);
        }
        else
        {
            defaults.AutoStart = IsAutoStartEnabled();
        }
        return defaults;
    }

    public static void Save(AppSettings settings)
    {
        try
        {
            Directory.CreateDirectory(FolderPath);
            var json = JsonSerializer.Serialize(settings, JsonOptions);
            File.WriteAllText(FilePath, json);
            SetAutoStart(settings.AutoStart);
        }
        catch
        {
        }
    }

    public static bool IsAutoStartEnabled()
    {
        try
        {
            using var key = Registry.CurrentUser.OpenSubKey(RunRegistryPath, false);
            return key?.GetValue(AppRunKeyName) is string val && !string.IsNullOrWhiteSpace(val);
        }
        catch
        {
            return false;
        }
    }

    public static void SetAutoStart(bool enable)
    {
        if (IsDevMode) return;

        try
        {
            using var key = Registry.CurrentUser.OpenSubKey(RunRegistryPath, true);
            if (key == null) return;
            if (enable)
            {
                var exePath = Environment.ProcessPath;
                if (!string.IsNullOrEmpty(exePath) &&
                    exePath.EndsWith(".exe", StringComparison.OrdinalIgnoreCase) &&
                    !Path.GetFileName(exePath).Equals("dotnet.exe", StringComparison.OrdinalIgnoreCase))
                {
                    key.SetValue(AppRunKeyName, $"\"{exePath}\" --silent");
                }
            }
            else
            {
                key.DeleteValue(AppRunKeyName, false);
            }
        }
        catch
        {
        }
    }

    public static bool IsWindowsDarkMode()
    {
        try
        {
            using var key = Registry.CurrentUser.OpenSubKey(
                @"Software\Microsoft\Windows\CurrentVersion\Themes\Personalize", false);
            var val = key?.GetValue("AppsUseLightTheme");
            if (val is int i) return i == 0;
        }
        catch
        {
        }
        return true;
    }
}
