// Copyright (c) 2026 PPN Systems. All rights reserved.

using System.Collections.Generic;
using System.IO;
using System.Text.Json;
using System.Text.Json.Serialization;
using Carbon.Desktop.Abstractions.Configuration;

namespace Carbon.Desktop.Rendering.Effects;

/// <summary>Deserialized <c>resources/vfx/vfx.json</c> spritesheet clip manifest (ADR-048, Native AOT).</summary>
internal sealed class VfxManifest
{
    [JsonPropertyName("schemaVersion")]
    public int SchemaVersion { get; set; }

    [JsonPropertyName("attribution")]
    public string Attribution { get; set; } = string.Empty;

    [JsonPropertyName("clips")]
    public List<VfxClipEntry> Clips { get; set; } = [];

    public static string? TryFindDirectory() =>
        ResourcePathLocator.TryFindDirectory("vfx.json", "vfx");

    public static VfxManifest? LoadOrNull(out string? directory)
    {
        directory = TryFindDirectory();
        if (directory is null)
        {
            return null;
        }

        string path = Path.Combine(directory, "vfx.json");
        if (!File.Exists(path))
        {
            return null;
        }

        return JsonSerializer.Deserialize(File.ReadAllBytes(path), VfxJsonContext.Default.VfxManifest);
    }
}
