using System.Collections.Generic;

namespace Ensign.Models;

/// <summary>
/// Persisted user configuration and event-to-audio mappings stored in %LocalAppData%\Ensign\settings.json.
/// </summary>
public sealed class AppSettings
{
    public bool StartupInternetCheck { get; set; } = true;
    public bool InternetMonitorEnabled { get; set; } = true;
    public bool ScreenLockEnabled { get; set; } = false;
    public bool ShutdownFarewellEnabled { get; set; } = true;

    public bool BatteryStartupLowEnabled { get; set; } = true;
    public bool BatteryLowEnabled { get; set; } = true;
    public bool PowerCableEnabled { get; set; } = true;
    public int BatteryThreshold { get; set; } = 20;

    public bool RunAtStartup { get; set; } = true;
    public bool AutoUpdateEnabled { get; set; } = true;
    public string? Language { get; set; }
    public bool ShowAllPackSounds { get; set; } = false;
    public double Volume { get; set; } = 1.0;
    public string ActivePackId { get; set; } = PresetIds.Cyclops;

    public Dictionary<string, string> EventVoices { get; set; } = CreateDefaultVoices();
    public Dictionary<string, string> CustomVoices { get; set; } = CreateDefaultVoices();

    public static Dictionary<string, string> CreateDefaultVoices() => new()
    {
        [SystemEventsKeys.StartupOnline] = "AllSistemsOnline.mp3",
        [SystemEventsKeys.StartupOffline] = "SomeSistemsNeedAttention.mp3",
        [SystemEventsKeys.NetworkLost] = "Sistem_Failier.mp3",
        [SystemEventsKeys.NetworkRestored] = "BiBip.mp3",
        [SystemEventsKeys.ScreenLock] = "Activating_defensive_shields.mp3",
        [SystemEventsKeys.ShutdownFarewell] = "EnginePoweringDown.mp3",
        [SystemEventsKeys.BatteryStartupLow] = "Emergency_power_only.mp3",
        [SystemEventsKeys.BatteryLow] = "Power_low.mp3",
        [SystemEventsKeys.PowerPlugged] = "Power_restored.mp3",
        [SystemEventsKeys.PowerUnpluggedNormal] = "Coffee_complated.mp3",
        [SystemEventsKeys.PowerUnpluggedEarly] = "Power_emergency.mp3"
    };
}

public static class SystemEventsKeys
{
    public const string StartupOnline = "StartupOnline";
    public const string StartupOffline = "StartupOffline";
    public const string NetworkLost = "NetworkLost";
    public const string NetworkRestored = "NetworkRestored";
    public const string ScreenLock = "ScreenLock";
    public const string ShutdownFarewell = "ShutdownFarewell";
    public const string BatteryStartupLow = "BatteryStartupLow";
    public const string BatteryLow = "BatteryLow";
    public const string PowerPlugged = "PowerPlugged";
    public const string PowerUnpluggedNormal = "PowerUnpluggedNormal";
    public const string PowerUnpluggedEarly = "PowerUnpluggedEarly";
}

public static class PresetIds
{
    public const string Cyclops = "cyclops";
    public const string Custom = "custom";
}
