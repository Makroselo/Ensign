using System;
using System.Collections.Generic;
using System.IO;
using System.Text.Json;
using Ensign.Models;

namespace Ensign.Services;

/// <summary>
/// Manages local application data under %LocalAppData%\Ensign\ using System.Text.Json.
/// </summary>
public sealed class StorageService
{
    private static readonly JsonSerializerOptions JsonOptions = new()
    {
        WriteIndented = true,
        PropertyNamingPolicy = JsonNamingPolicy.CamelCase
    };

    public string RootPath { get; }
    public string AudioRootPath { get; }
    public string SettingsFilePath { get; }
    public string PacksFilePath { get; }

    public StorageService()
    {
        var localAppData = Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData);
        RootPath = Path.Combine(localAppData, "Ensign");
        AudioRootPath = Path.Combine(RootPath, "Audio");
        SettingsFilePath = Path.Combine(RootPath, "settings.json");
        PacksFilePath = Path.Combine(RootPath, "installed_packs.json");

        Directory.CreateDirectory(RootPath);
        Directory.CreateDirectory(AudioRootPath);
    }

    public AppSettings LoadSettings()
    {
        if (!File.Exists(SettingsFilePath))
        {
            var defaults = new AppSettings();
            SaveSettings(defaults);
            return defaults;
        }

        try
        {
            var json = File.ReadAllText(SettingsFilePath);
            var settings = JsonSerializer.Deserialize<AppSettings>(json, JsonOptions) ?? new AppSettings();
            MigrateLegacyWavDefaults(settings);
            return settings;
        }
        catch
        {
            return new AppSettings();
        }
    }

    private void MigrateLegacyWavDefaults(AppSettings settings)
    {
        bool changed = false;
        foreach (var dict in new[] { settings.EventVoices, settings.CustomVoices })
        {
            foreach (var key in dict.Keys.ToList())
            {
                var val = dict[key];
                if (string.IsNullOrWhiteSpace(val) || !val.EndsWith(".wav", StringComparison.OrdinalIgnoreCase))
                    continue;

                var mp3Candidate = Path.ChangeExtension(val, ".mp3");
                var wavInCyclops = Path.Combine(AudioRootPath, PresetIds.Cyclops, val);
                var mp3InCyclops = Path.Combine(AudioRootPath, PresetIds.Cyclops, mp3Candidate);

                if (!File.Exists(wavInCyclops) && (File.Exists(mp3InCyclops) || !val.StartsWith("custom/", StringComparison.OrdinalIgnoreCase)))
                {
                    dict[key] = mp3Candidate;
                    changed = true;
                }
            }
        }

        if (changed)
        {
            SaveSettings(settings);
        }
    }

    public void SaveSettings(AppSettings settings)
    {
        Directory.CreateDirectory(RootPath);
        var json = JsonSerializer.Serialize(settings, JsonOptions);
        File.WriteAllText(SettingsFilePath, json);
    }

    public List<InstalledPackInfo> LoadInstalledPacks()
    {
        if (!File.Exists(PacksFilePath))
            return [];

        try
        {
            var json = File.ReadAllText(PacksFilePath);
            return JsonSerializer.Deserialize<List<InstalledPackInfo>>(json, JsonOptions) ?? [];
        }
        catch
        {
            return [];
        }
    }

    public void SaveInstalledPacks(IEnumerable<InstalledPackInfo> packs)
    {
        Directory.CreateDirectory(RootPath);
        var json = JsonSerializer.Serialize(packs, JsonOptions);
        File.WriteAllText(PacksFilePath, json);
    }

    public string GetPackAudioDirectory(string packId)
    {
        var dir = Path.Combine(AudioRootPath, packId);
        Directory.CreateDirectory(dir);
        return dir;
    }
}
