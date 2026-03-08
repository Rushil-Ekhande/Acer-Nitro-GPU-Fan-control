using System.Management;
using System.Runtime.InteropServices;
using System.Security.Principal;
using NitroFanControl.App.Models;

namespace NitroFanControl.App.Services;

public sealed class AcerNitroPlatform
{
    private const string TargetVendor = "Acer";
    private const string TargetModel = "Nitro AN515-45";
    private const uint PlatformProfileIndex = 0x0B;

    private readonly ActivityLog _log;
    private bool _supportsPlatformProfiles = true;
    private bool _platformProfileFallbackLogged;

    public AcerNitroPlatform(ActivityLog log)
    {
        _log = log;
        Fingerprint = ReadFingerprint();
        CanWrite = Fingerprint.IsAdministrator && Fingerprint.IsExactModelMatch;
        _log.Write($"Fingerprint detected: {Fingerprint.Vendor} {Fingerprint.Model}, BIOS {Fingerprint.BiosVersion}, admin={Fingerprint.IsAdministrator}, exactModel={Fingerprint.IsExactModelMatch}");
    }

    public DeviceFingerprint Fingerprint { get; }

    public bool CanWrite { get; }

    public bool SupportsPlatformProfiles => _supportsPlatformProfiles;

    public TelemetrySnapshot ReadTelemetry()
    {
        ushort supportedSensors = GetSupportedSensors();

        int? cpuTemp = HasSensor(supportedSensors, AcerPredatorSensor.CpuTemperature)
            ? ReadSensor(AcerPredatorSensor.CpuTemperature)
            : null;
        int? gpuTemp = HasSensor(supportedSensors, AcerPredatorSensor.GpuTemperature)
            ? ReadSensor(AcerPredatorSensor.GpuTemperature)
            : null;
        int? cpuRpm = HasSensor(supportedSensors, AcerPredatorSensor.CpuFanSpeed)
            ? ReadSensor(AcerPredatorSensor.CpuFanSpeed)
            : null;
        int? gpuRpm = HasSensor(supportedSensors, AcerPredatorSensor.GpuFanSpeed)
            ? ReadSensor(AcerPredatorSensor.GpuFanSpeed)
            : null;

        byte? cpuFanPercent = TryGetFanPercent(AcerGamingFanId.CpuFan);
        byte? gpuFanPercent = TryGetFanPercent(AcerGamingFanId.GpuFan);
        AcerGamingFanMode? cpuMode = TryGetFanMode(AcerGamingFanBitmap.Cpu);
        AcerGamingFanMode? gpuMode = TryGetFanMode(AcerGamingFanBitmap.Gpu);
        AcerPlatformProfile? profile = TryGetPlatformProfile();
        bool onAcPower = ReadSystemPowerStatus().ACLineStatus == 1;

        bool sensorsHealthy = IsHealthyTemperature(cpuTemp)
                              && IsHealthyTemperature(gpuTemp)
                              && IsHealthyRpm(cpuRpm)
                              && IsHealthyRpm(gpuRpm);

        return new TelemetrySnapshot(
            DateTimeOffset.UtcNow,
            cpuTemp,
            gpuTemp,
            cpuRpm,
            gpuRpm,
            cpuFanPercent,
            gpuFanPercent,
            cpuMode.HasValue ? GetFanModeLabel(cpuMode.Value) : "Unavailable",
            gpuMode.HasValue ? GetFanModeLabel(gpuMode.Value) : "Unavailable",
            profile.HasValue ? GetPlatformProfileLabel(profile.Value) : GetPlatformProfileStatusLabel(),
            onAcPower,
            sensorsHealthy);
    }

    public string GetPresetNarrative(FanPreset preset)
    {
        if (_supportsPlatformProfiles)
        {
            return preset switch
            {
                FanPreset.Quiet => "Quiet profile with Acer automatic fan behavior.",
                FanPreset.Balanced => "Balanced Acer behavior with automatic fan control.",
                FanPreset.Performance => "Performance Acer behavior with automatic fan control.",
                FanPreset.MaxCooling => "Turbo fan mode for the strongest cooling path exposed by this firmware.",
                _ => "Returned control to Acer automatic fan behavior."
            };
        }

        return preset switch
        {
            FanPreset.Quiet => "Fan-only fallback: Acer automatic fan behavior.",
            FanPreset.Balanced => "Fan-only fallback: Acer automatic fan behavior.",
            FanPreset.Performance => "Fan-only fallback: turbo fan behavior for stronger cooling.",
            FanPreset.MaxCooling => "Fan-only fallback: turbo fan behavior for maximum supported cooling.",
            _ => "Returned control to Acer automatic fan behavior."
        };
    }

    public void ApplyPreset(FanPreset preset)
    {
        EnsureWritable();

        switch (preset)
        {
            case FanPreset.Quiet:
                TrySetPlatformProfile(AcerPlatformProfile.Quiet);
                SetAllFans(AcerGamingFanMode.Auto);
                _log.Write("Applied Quiet preset.");
                break;
            case FanPreset.Balanced:
                TrySetPlatformProfile(AcerPlatformProfile.Balanced);
                SetAllFans(AcerGamingFanMode.Auto);
                _log.Write("Applied Balanced preset.");
                break;
            case FanPreset.Performance:
                if (_supportsPlatformProfiles)
                {
                    TrySetPlatformProfile(AcerPlatformProfile.Performance);
                    SetAllFans(AcerGamingFanMode.Auto);
                }
                else
                {
                    SetAllFans(AcerGamingFanMode.Turbo);
                }
                _log.Write("Applied Performance preset.");
                break;
            case FanPreset.MaxCooling:
                TrySetPlatformProfile(AcerPlatformProfile.Balanced);
                SetAllFans(AcerGamingFanMode.Turbo);
                _log.Write("Applied Max Cooling preset.");
                break;
            default:
                RestoreAutomatic();
                break;
        }
    }

    public void RestoreAutomatic()
    {
        EnsureWritable();
        SetAllFans(AcerGamingFanMode.Auto);
        TrySetPlatformProfile(AcerPlatformProfile.Balanced);
        _log.Write("Restored Acer automatic fan behavior.");
    }

    private DeviceFingerprint ReadFingerprint()
    {
        string vendor = string.Empty;
        string model = string.Empty;
        string biosVersion = string.Empty;
        DateTime? biosReleaseDate = null;

        using (var searcher = new ManagementObjectSearcher(
                   "root\\CIMV2",
                   "SELECT Vendor, Name FROM Win32_ComputerSystemProduct"))
        {
            foreach (ManagementObject item in searcher.Get())
            {
                vendor = item["Vendor"]?.ToString() ?? string.Empty;
                model = item["Name"]?.ToString() ?? string.Empty;
                break;
            }
        }

        using (var searcher = new ManagementObjectSearcher(
                   "root\\CIMV2",
                   "SELECT SMBIOSBIOSVersion, ReleaseDate FROM Win32_BIOS"))
        {
            foreach (ManagementObject item in searcher.Get())
            {
                biosVersion = item["SMBIOSBIOSVersion"]?.ToString() ?? string.Empty;

                if (item["ReleaseDate"]?.ToString() is { Length: > 0 } releaseDateRaw)
                {
                    biosReleaseDate = ManagementDateTimeConverter.ToDateTime(releaseDateRaw);
                }

                break;
            }
        }

        bool isAdmin = IsAdministrator();
        bool isExactModel = string.Equals(vendor.Trim(), TargetVendor, StringComparison.OrdinalIgnoreCase)
                            && string.Equals(model.Trim(), TargetModel, StringComparison.OrdinalIgnoreCase);

        return new DeviceFingerprint(vendor.Trim(), model.Trim(), biosVersion.Trim(), biosReleaseDate, isAdmin, isExactModel);
    }

    private void EnsureWritable()
    {
        if (!CanWrite)
        {
            throw new InvalidOperationException("Write access is blocked until the app is running as administrator on Acer Nitro AN515-45.");
        }
    }

    private static bool IsAdministrator()
    {
        using WindowsIdentity identity = WindowsIdentity.GetCurrent();
        WindowsPrincipal principal = new(identity);
        return principal.IsInRole(WindowsBuiltInRole.Administrator);
    }

    private ushort GetSupportedSensors()
    {
        ulong result = InvokeGetterU64("GetGamingSysInfo", 0x0000);
        return (ushort)((result >> 24) & 0xFFFF);
    }

    private static bool HasSensor(ushort supportedSensors, AcerPredatorSensor sensor)
    {
        int bitIndex = (int)sensor - 1;
        return bitIndex >= 0 && (supportedSensors & (1 << bitIndex)) != 0;
    }

    private int ReadSensor(AcerPredatorSensor sensor)
    {
        uint command = 0x0001u | ((uint)sensor << 8);
        ulong result = InvokeGetterU64("GetGamingSysInfo", command);
        return (int)((result >> 8) & 0xFFFF);
    }

    private byte? TryGetFanPercent(AcerGamingFanId fanId)
    {
        try
        {
            ulong result = InvokeGetterU64("GetGamingFanSpeed", (uint)fanId);
            return (byte)((result >> 8) & 0xFF);
        }
        catch (Exception exception)
        {
            _log.Write($"Fan target read failed for {fanId}: {exception.Message}");
            return null;
        }
    }

    private AcerGamingFanMode? TryGetFanMode(AcerGamingFanBitmap fanBitmap)
    {
        try
        {
            ulong result = InvokeGetterU64("GetGamingFanBehavior", (uint)fanBitmap);
            return fanBitmap switch
            {
                AcerGamingFanBitmap.Cpu => (AcerGamingFanMode)((result >> 8) & 0x3),
                AcerGamingFanBitmap.Gpu => (AcerGamingFanMode)((result >> 14) & 0x3),
                _ => null
            };
        }
        catch (Exception exception)
        {
            _log.Write($"Fan mode read failed for {fanBitmap}: {exception.Message}");
            return null;
        }
    }

    private AcerPlatformProfile? TryGetPlatformProfile()
    {
        if (!_supportsPlatformProfiles)
        {
            return null;
        }

        try
        {
            ulong result = InvokeGetterU64("GetGamingMiscSetting", PlatformProfileIndex);
            return (AcerPlatformProfile)((result >> 8) & 0xFF);
        }
        catch (Exception exception)
        {
            DisablePlatformProfiles(exception, "read");
            return null;
        }
    }

    private void TrySetPlatformProfile(AcerPlatformProfile profile)
    {
        if (!_supportsPlatformProfiles)
        {
            return;
        }

        ulong input = PlatformProfileIndex | ((ulong)profile << 8);
        try
        {
            uint status = InvokeSetterU32("SetGamingMiscSetting", input);
            EnsureSuccess(status, $"Failed to set platform profile to {GetPlatformProfileLabel(profile)}");
        }
        catch (Exception exception)
        {
            DisablePlatformProfiles(exception, "write");
        }
    }

    private void SetAllFans(AcerGamingFanMode mode)
    {
        SetFanMode(AcerGamingFanBitmap.Cpu | AcerGamingFanBitmap.Gpu, mode);
    }

    private void SetFanMode(AcerGamingFanBitmap fanBitmap, AcerGamingFanMode mode)
    {
        ulong input = (ulong)fanBitmap;

        if ((fanBitmap & AcerGamingFanBitmap.Cpu) != 0)
        {
            input |= (ulong)mode << 16;
        }

        if ((fanBitmap & AcerGamingFanBitmap.Gpu) != 0)
        {
            input |= (ulong)mode << 22;
        }

        uint status = InvokeSetterU32("SetGamingFanBehavior", input);
        EnsureSuccess(status, $"Failed to set fan mode to {GetFanModeLabel(mode)}");
    }

    private ulong InvokeGetterU64(string methodName, uint input)
    {
        object output = InvokeGamingMethod(methodName, input);
        ulong result = Convert.ToUInt64(output);
        byte status = (byte)(result & 0xFF);

        if (status != 0)
        {
            throw new InvalidOperationException($"{methodName} returned firmware status 0x{status:X2}.");
        }

        return result;
    }

    private uint InvokeSetterU32(string methodName, ulong input)
    {
        object output = InvokeGamingMethod(methodName, input);
        return Convert.ToUInt32(output);
    }

    private static void EnsureSuccess(uint status, string message)
    {
        if (status != 0)
        {
            throw new InvalidOperationException($"{message} Firmware status 0x{status:X2}.");
        }
    }

    private static bool IsHealthyTemperature(int? temperature)
    {
        return temperature is null || temperature is >= 0 and <= 115;
    }

    private static bool IsHealthyRpm(int? rpm)
    {
        return rpm is null || rpm is >= 0 and <= 9000;
    }

    private void DisablePlatformProfiles(Exception exception, string operation)
    {
        _supportsPlatformProfiles = false;

        if (_platformProfileFallbackLogged)
        {
            return;
        }

        _platformProfileFallbackLogged = true;
        _log.Write($"Platform profile {operation} unsupported on this BIOS: {exception.Message}. Falling back to fan-only presets.");
    }

    private string GetPlatformProfileStatusLabel()
    {
        return _supportsPlatformProfiles ? "Unavailable" : "Unsupported by BIOS";
    }

    private object InvokeGamingMethod(string methodName, object input)
    {
        ManagementScope scope = new(@"root\WMI");
        scope.Connect();

        using ManagementObject target = GetGamingFunctionInstance(scope);
        using ManagementBaseObject inParameters = target.GetMethodParameters(methodName);
        inParameters["gmInput"] = CoerceMethodInput(inParameters, input);

        using ManagementBaseObject? outParameters = target.InvokeMethod(methodName, inParameters, null);

        if (outParameters is null)
        {
            throw new InvalidOperationException($"{methodName} returned no WMI output.");
        }

        object? gmOutput = outParameters["gmOutput"];

        if (gmOutput is null)
        {
            throw new InvalidOperationException($"{methodName} returned an empty gmOutput field.");
        }

        return gmOutput;
    }

    private static ManagementObject GetGamingFunctionInstance(ManagementScope scope)
    {
        using ManagementObjectSearcher searcher = new(
            scope,
            new ObjectQuery("SELECT * FROM AcerGamingFunction"));
        using ManagementObjectCollection results = searcher.Get();

        foreach (ManagementObject instance in results)
        {
            return instance;
        }

        throw new InvalidOperationException("AcerGamingFunction instance was not found in root\\WMI.");
    }

    private static object CoerceMethodInput(ManagementBaseObject inParameters, object input)
    {
        PropertyData property = inParameters.Properties["gmInput"];

        return property.Type switch
        {
            CimType.UInt64 => Convert.ToUInt64(input),
            CimType.UInt32 => Convert.ToUInt32(input),
            CimType.UInt16 => Convert.ToUInt16(input),
            CimType.UInt8 => Convert.ToByte(input),
            _ => input
        };
    }

    [DllImport("kernel32.dll")]
    private static extern bool GetSystemPowerStatus(out SystemPowerStatus systemPowerStatus);

    private static SystemPowerStatus ReadSystemPowerStatus()
    {
        return GetSystemPowerStatus(out SystemPowerStatus status)
            ? status
            : throw new InvalidOperationException("Unable to read system power status.");
    }

    [StructLayout(LayoutKind.Sequential)]
    private struct SystemPowerStatus
    {
        public byte ACLineStatus;
        public byte BatteryFlag;
        public byte BatteryLifePercent;
        public byte SystemStatusFlag;
        public int BatteryLifeTime;
        public int BatteryFullLifeTime;
    }

    [Flags]
    private enum AcerGamingFanBitmap : ushort
    {
        Cpu = 0x0001,
        Gpu = 0x0008
    }

    private enum AcerGamingFanId : byte
    {
        CpuFan = 0x01,
        GpuFan = 0x04
    }

    private enum AcerGamingFanMode : byte
    {
        Auto = 0x01,
        Turbo = 0x02,
        Custom = 0x03
    }

    private enum AcerPredatorSensor : byte
    {
        CpuTemperature = 0x01,
        CpuFanSpeed = 0x02,
        GpuFanSpeed = 0x06,
        GpuTemperature = 0x0A
    }

    private enum AcerPlatformProfile : byte
    {
        Quiet = 0x00,
        Balanced = 0x01,
        Performance = 0x04,
        Turbo = 0x05,
        Eco = 0x06
    }

    private static string GetFanModeLabel(AcerGamingFanMode mode)
    {
        return mode switch
        {
            AcerGamingFanMode.Auto => "Auto",
            AcerGamingFanMode.Turbo => "Turbo",
            AcerGamingFanMode.Custom => "Custom",
            _ => "Unknown"
        };
    }

    private static string GetPlatformProfileLabel(AcerPlatformProfile profile)
    {
        return profile switch
        {
            AcerPlatformProfile.Quiet => "Quiet",
            AcerPlatformProfile.Balanced => "Balanced",
            AcerPlatformProfile.Performance => "Performance",
            AcerPlatformProfile.Turbo => "Turbo",
            AcerPlatformProfile.Eco => "Eco",
            _ => "Unknown"
        };
    }
}