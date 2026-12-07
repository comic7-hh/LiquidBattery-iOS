namespace LiquidBattery.Hardware.Providers;

public interface IBatteryProvider
{
    string ProviderName { get; }
    Task<List<DeviceBatteryInfo>> ProbeAsync(IReadOnlyList<HidEndpointInfo> endpoints, CancellationToken ct);
}
