using System;
using System.Collections.Generic;
using System.IO;
using System.IO.Compression;
using System.Linq;
using System.Net.Http;
using System.Text.Json;
using System.Threading;
using System.Threading.Tasks;
using Ensign.Models;

namespace Ensign.Services;

/// <summary>
/// Fetches DLC sound pack catalogs from GitHub JSON, downloads .zip archives, and scans local .wav files.
/// </summary>
public sealed class DlcService
{
    // Public GitHub raw URL for the Ensign sound packs catalog index.
    public const string DefaultCatalogUrl =
        "https://raw.githubusercontent.com/Makroselo/Ensign-Packs/main/packs-index.json";

    private static readonly HttpClient Http = new()
    {
        Timeout = TimeSpan.FromSeconds(30)
    };

    private static readonly JsonSerializerOptions JsonOptions = new()
    {
        PropertyNameCaseInsensitive = true
    };

    private readonly StorageService _storage;

    public DlcService(StorageService storage)
    {
        _storage = storage;
    }

    public async Task<List<SoundPackManifest>> FetchCatalogAsync(
        string? catalogUrl = null,
        CancellationToken ct = default)
    {
        var url = string.IsNullOrWhiteSpace(catalogUrl) ? DefaultCatalogUrl : catalogUrl;
        var json = await Http.GetStringAsync(url, ct);
        return JsonSerializer.Deserialize<List<SoundPackManifest>>(json, JsonOptions) ?? [];
    }

    public async Task DownloadAndInstallPackAsync(
        SoundPackManifest pack,
        IProgress<double>? progress = null,
        CancellationToken ct = default)
    {
        var tempZip = Path.Combine(Path.GetTempPath(), $"ensign_{pack.Id}_{Guid.NewGuid():N}.zip");
        try
        {
            using (var response = await Http.GetAsync(pack.ZipUrl, HttpCompletionOption.ResponseHeadersRead, ct))
            {
                response.EnsureSuccessStatusCode();
                var totalBytes = response.Content.Headers.ContentLength ?? pack.SizeBytes;

                await using var contentStream = await response.Content.ReadAsStreamAsync(ct);
                await using var fileStream = File.Create(tempZip);

                var buffer = new byte[81920];
                long totalRead = 0;
                int bytesRead;

                while ((bytesRead = await contentStream.ReadAsync(buffer, ct)) > 0)
                {
                    await fileStream.WriteAsync(buffer.AsMemory(0, bytesRead), ct);
                    totalRead += bytesRead;
                    if (totalBytes > 0)
                    {
                        progress?.Report(Math.Clamp((double)totalRead / totalBytes * 100.0, 0, 100));
                    }
                }
            }

            var targetDir = _storage.GetPackAudioDirectory(pack.Id);
            if (Directory.Exists(targetDir))
            {
                Directory.Delete(targetDir, recursive: true);
            }
            Directory.CreateDirectory(targetDir);

            ZipFile.ExtractToDirectory(tempZip, targetDir, overwriteFiles: true);
            FlattenSingleSubdirectory(targetDir);

            var installed = _storage.LoadInstalledPacks();
            installed.RemoveAll(p => string.Equals(p.Id, pack.Id, StringComparison.OrdinalIgnoreCase));
            installed.Add(new InstalledPackInfo
            {
                Id = pack.Id,
                Name = pack.Name,
                Version = pack.Version,
                InstalledAtUtc = DateTime.UtcNow,
                DefaultMappings = new Dictionary<string, string>(pack.DefaultMappings),
                ExtraEventSounds = new Dictionary<string, List<string>>(pack.ExtraEventSounds)
            });
            _storage.SaveInstalledPacks(installed);
        }
        finally
        {
            if (File.Exists(tempZip))
            {
                try { File.Delete(tempZip); } catch { }
            }
        }
    }

    private static readonly string[] SupportedExtensions = [".wav", ".mp3", ".m4a", ".wma"];
    private const string HiddenEasterEggName = "You_re_the_best_pilot_on_the_planet";

    public static bool IsSupportedAudioFile(string path)
    {
        var ext = Path.GetExtension(path);
        return SupportedExtensions.Any(e => string.Equals(e, ext, StringComparison.OrdinalIgnoreCase));
    }

    private static bool IsHiddenFromList(string path) =>
        string.Equals(Path.GetFileNameWithoutExtension(path), HiddenEasterEggName, StringComparison.OrdinalIgnoreCase);

    private static void FlattenSingleSubdirectory(string targetDir)
    {
        var files = Directory.GetFiles(targetDir);
        var subDirs = Directory.GetDirectories(targetDir);

        if (files.Length == 0 && subDirs.Length == 1)
        {
            var nestedDir = subDirs[0];
            foreach (var file in Directory.GetFiles(nestedDir))
            {
                var dest = Path.Combine(targetDir, Path.GetFileName(file));
                File.Move(file, dest, overwrite: true);
            }
            foreach (var dir in Directory.GetDirectories(nestedDir))
            {
                var dest = Path.Combine(targetDir, Path.GetFileName(dir));
                Directory.Move(dir, dest);
            }
            Directory.Delete(nestedDir, recursive: true);
        }
    }

    public string? ImportCustomSoundForEvent(string eventKey, string sourceFile)
    {
        if (!File.Exists(sourceFile) || !IsSupportedAudioFile(sourceFile))
            return null;

        var customEventDir = Path.Combine(_storage.GetPackAudioDirectory(PresetIds.Custom), eventKey);
        Directory.CreateDirectory(customEventDir);

        var fileName = Path.GetFileName(sourceFile);
        var dest = Path.Combine(customEventDir, fileName);
        File.Copy(sourceFile, dest, overwrite: true);

        return $"custom/{eventKey}/{fileName}";
    }

    public bool IsCustomSound(string? relativeAudioName) =>
        !string.IsNullOrWhiteSpace(relativeAudioName) &&
        relativeAudioName.StartsWith("custom/", StringComparison.OrdinalIgnoreCase);

    public bool DeleteCustomSound(string relativeAudioName)
    {
        if (!IsCustomSound(relativeAudioName))
            return false;

        var customDir = Path.GetFullPath(_storage.GetPackAudioDirectory("custom"));
        var fileName = relativeAudioName["custom/".Length..];
        var fullPath = Path.GetFullPath(Path.Combine(customDir, fileName));

        if (!fullPath.StartsWith(customDir, StringComparison.OrdinalIgnoreCase) || !File.Exists(fullPath))
            return false;

        File.Delete(fullPath);
        return true;
    }

    public bool HasPackAudioFiles(string packId)
    {
        var dir = Path.Combine(_storage.AudioRootPath, packId);
        return Directory.Exists(dir) &&
               Directory.EnumerateFiles(dir, "*.*", SearchOption.AllDirectories).Any(IsSupportedAudioFile);
    }

    public bool IsPackIntegrityValid(SoundPackManifest pack, InstalledPackInfo? installed = null)
    {
        if (!HasPackAudioFiles(pack.Id))
            return false;

        var defaultMappings = pack.DefaultMappings.Count > 0
            ? pack.DefaultMappings
            : installed?.DefaultMappings;
        var extraSounds = pack.ExtraEventSounds.Count > 0
            ? pack.ExtraEventSounds
            : installed?.ExtraEventSounds;

        var expectedFiles = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        if (defaultMappings is not null)
        {
            foreach (var file in defaultMappings.Values)
            {
                if (!string.IsNullOrWhiteSpace(file) && file != "-")
                    expectedFiles.Add(file);
            }
        }

        if (extraSounds is not null)
        {
            foreach (var list in extraSounds.Values)
            {
                foreach (var file in list)
                {
                    if (!string.IsNullOrWhiteSpace(file) && file != "-")
                        expectedFiles.Add(file);
                }
            }
        }

        var packDir = _storage.GetPackAudioDirectory(pack.Id);
        foreach (var expected in expectedFiles)
        {
            var normalized = expected.Replace('/', Path.DirectorySeparatorChar).TrimStart(Path.DirectorySeparatorChar);
            var candidateInPack = Path.Combine(packDir, normalized);
            var candidateInRoot = Path.Combine(_storage.AudioRootPath, normalized);

            string? resolved = File.Exists(candidateInPack)
                ? candidateInPack
                : File.Exists(candidateInRoot)
                    ? candidateInRoot
                    : null;

            if (resolved is null || new FileInfo(resolved).Length == 0)
                return false;
        }

        return true;
    }

    public async Task<bool> EnsureDefaultPackAsync(
        IProgress<double>? progress = null,
        CancellationToken ct = default)
    {
        if (HasPackAudioFiles(PresetIds.Cyclops))
            return false;

        var catalog = await FetchCatalogAsync(ct: ct);
        var defaultPack = catalog.FirstOrDefault(
            p => string.Equals(p.Id, PresetIds.Cyclops, StringComparison.OrdinalIgnoreCase))
            ?? catalog.FirstOrDefault();

        if (defaultPack is null)
            return false;

        await DownloadAndInstallPackAsync(defaultPack, progress, ct);
        return true;
    }

    private static Dictionary<string, List<string>> CreateCyclopsExtraSounds() => new()
    {
        [SystemEventsKeys.BatteryLow] =
        [
            "Pasing_safe_depth.mp3",
            "Maximum_depth_reachet_hull_demage_iminant.mp3"
        ]
    };

    public sealed record AudioOption(string Value, string DisplayName, string DropdownDisplayName)
    {
        public override string ToString() => DisplayName;
    }

    /// <summary>
    /// Lists audio options scoped to a specific event unless ShowAllPackSounds ("Her yer, her yerde") is enabled.
    /// </summary>
    public List<AudioOption> GetAvailableAudioOptionsForEvent(AppSettings settings, string eventKey)
    {
        var results = new SortedSet<string>(StringComparer.OrdinalIgnoreCase);

        if (settings.ShowAllPackSounds)
        {
            if (Directory.Exists(_storage.AudioRootPath))
            {
                foreach (var file in Directory.EnumerateFiles(_storage.AudioRootPath, "*.*", SearchOption.AllDirectories)
                             .Where(f => IsSupportedAudioFile(f) && !IsHiddenFromList(f)))
                {
                    var rel = Path.GetRelativePath(_storage.AudioRootPath, file).Replace('\\', '/');
                    results.Add(rel);
                }
            }
        }
        else
        {
            // 1. Preset default for this specific event
            var defaults = GetPresets()
                .FirstOrDefault(p => string.Equals(p.Id, settings.ActivePackId, StringComparison.OrdinalIgnoreCase))
                ?.DefaultMappings ?? AppSettings.CreateDefaultVoices();

            if (defaults.TryGetValue(eventKey, out var defaultFile) &&
                !string.IsNullOrWhiteSpace(defaultFile) &&
                defaultFile != "-")
            {
                results.Add(defaultFile);
            }

            // 2. Pack-defined extra sounds for this specific event
            var installed = _storage.LoadInstalledPacks().FirstOrDefault(
                p => string.Equals(p.Id, settings.ActivePackId, StringComparison.OrdinalIgnoreCase));

            var extras = installed is not null && installed.ExtraEventSounds.Count > 0
                ? installed.ExtraEventSounds
                : CreateCyclopsExtraSounds();

            if (extras.TryGetValue(eventKey, out var extraList))
            {
                foreach (var item in extraList)
                {
                    if (!string.IsNullOrWhiteSpace(item))
                        results.Add(item);
                }
            }

            // 3. User-added custom sounds specifically for this event
            var customEventDir = Path.Combine(_storage.GetPackAudioPath(PresetIds.Custom), eventKey);
            if (Directory.Exists(customEventDir))
            {
                foreach (var file in Directory.EnumerateFiles(customEventDir, "*.*", SearchOption.TopDirectoryOnly)
                             .Where(f => IsSupportedAudioFile(f) && !IsHiddenFromList(f)))
                {
                    results.Add($"custom/{eventKey}/{Path.GetFileName(file)}");
                }
            }
        }

        var list = new List<AudioOption>(results.Count + 1) { new("-", "-", "-") };
        foreach (var value in results)
        {
            list.Add(new AudioOption(
                value,
                FormatAudioDisplayName(value, showAllPackSounds: false),
                FormatAudioDisplayName(value, settings.ShowAllPackSounds)));
        }
        return list;
    }

    private static string FormatAudioDisplayName(string value, bool showAllPackSounds)
    {
        if (string.IsNullOrWhiteSpace(value) || value == "-")
            return "-";

        if (!showAllPackSounds)
            return Path.GetFileNameWithoutExtension(value);

        return Path.ChangeExtension(value, null)?.Replace('\\', '/') ?? value;
    }

    public sealed record PresetOption(string Id, string DisplayName, Dictionary<string, string>? DefaultMappings)
    {
        public override string ToString() => DisplayName;
    }

    public List<PresetOption> GetPresets()
    {
        var presets = new List<PresetOption>
        {
            new(PresetIds.Cyclops, LocalizationService.Get("Preset.CyclopsDefault"), AppSettings.CreateDefaultVoices())
        };

        foreach (var pack in _storage.LoadInstalledPacks())
        {
            if (string.Equals(pack.Id, PresetIds.Cyclops, StringComparison.OrdinalIgnoreCase) ||
                string.Equals(pack.Id, PresetIds.Custom, StringComparison.OrdinalIgnoreCase))
                continue;

            var mappings = pack.DefaultMappings.Count > 0
                ? pack.DefaultMappings
                : AppSettings.CreateDefaultVoices();

            presets.Add(new PresetOption(pack.Id, pack.Name, mappings));
        }

        presets.Add(new PresetOption(PresetIds.Custom, LocalizationService.Get("Preset.Custom"), null));
        return presets;
    }
}
