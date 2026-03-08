namespace NitroFanControl.App.Models;

public enum FanPreset
{
    Quiet,
    Balanced,
    Performance,
    MaxCooling,
    RestoreAutomatic
}

public static class FanPresetExtensions
{
    public static string GetLabel(this FanPreset preset)
    {
        return preset switch
        {
            FanPreset.Quiet => "Quiet",
            FanPreset.Balanced => "Balanced",
            FanPreset.Performance => "Performance",
            FanPreset.MaxCooling => "Max Cooling",
            _ => "OEM Auto"
        };
    }

    public static string GetNarrative(this FanPreset preset)
    {
        return preset switch
        {
            FanPreset.Quiet => "Quiet-oriented Acer cooling behavior.",
            FanPreset.Balanced => "Balanced Acer cooling behavior.",
            FanPreset.Performance => "Stronger Acer cooling behavior.",
            FanPreset.MaxCooling => "Maximum cooling on the supported Acer control path.",
            _ => "Returned control to Acer automatic fan behavior."
        };
    }
}