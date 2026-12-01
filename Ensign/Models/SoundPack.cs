using System;
using System.Collections.Generic;

namespace Ensign.Models;

/// <summary>
/// Metadata for a downloadable or locally installed DLC sound pack.
/// </summary>
public sealed class SoundPackManifest
{
    public string Id { get; set; } = string.Empty;
    public string Name { get; set; } = string.Empty;
    public string Version { get; set; } = "1.0.0";
    public string Description { get; set; } = string.Empty;
    public string ZipUrl { get; set; } = string.Empty;
    public long SizeBytes { get; set; }
    public Dictionary<string, string> DefaultMappings { get; set; } = new();
    public Dictionary<string, List<string>> ExtraEventSounds { get; set; } = new();
}

public sealed class InstalledPackInfo
{
    public string Id { get; set; } = string.Empty;
    public string Name { get; set; } = string.Empty;
    public string Version { get; set; } = "1.0.0";
    public DateTime InstalledAtUtc { get; set; } = DateTime.UtcNow;
    public Dictionary<string, string> DefaultMappings { get; set; } = new();
    public Dictionary<string, List<string>> ExtraEventSounds { get; set; } = new();
}
