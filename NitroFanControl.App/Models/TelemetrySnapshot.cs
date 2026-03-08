namespace NitroFanControl.App.Models;

public sealed record TelemetrySnapshot(
    DateTimeOffset Timestamp,
    int? CpuTemperatureCelsius,
    int? GpuTemperatureCelsius,
    int? CpuFanRpm,
    int? GpuFanRpm,
    byte? CpuFanPercent,
    byte? GpuFanPercent,
    string CpuFanModeLabel,
    string GpuFanModeLabel,
    string PlatformProfileLabel,
    bool OnAcPower,
    bool SensorsHealthy);

public sealed record DeviceFingerprint(
    string Vendor,
    string Model,
    string BiosVersion,
    DateTime? BiosReleaseDate,
    bool IsAdministrator,
    bool IsExactModelMatch);