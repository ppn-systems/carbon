// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Collections.Generic;
using System.IO;
using System.Text.Json;
using System.Text.Json.Serialization;
using Carbon.App.Abstractions.Configuration;

namespace Carbon.App.Rendering.Effects.Sheets;

/// <summary>Deserialized <c>resources/vfx/vfx.json</c> spritesheet clip manifest (ADR-048, Native AOT).</summary>
internal sealed class VfxManifest
{
    [JsonPropertyName("schemaVersion")]
    public int SchemaVersion { get; set; }

    [JsonPropertyName("attribution")]
    public string Attribution { get; set; } = string.Empty;

    [JsonPropertyName("clips")]
    public List<VfxClipEntry> Clips { get; set; } = [];

    public static string? TryFindDirectory() => TryFindDirectory(ResourcePathLocator.Machine());

    public static string? TryFindDirectory(ResourceRoots resources) => resources.TryFindDirectory("vfx.json", "vfx");

    public static VfxManifest? LoadOrNull(out string? directory) => LoadOrNull(ResourcePathLocator.Machine(), out directory);

    public static VfxManifest? LoadOrNull(ResourceRoots resources, out string? directory)
    {
        directory = TryFindDirectory(resources);
        return directory is null ? null : TryLoadFromDirectory(directory, reportMalformedToStderr: false);
    }

    public static VfxManifest? TryLoadFromDirectory(string directory, bool reportMalformedToStderr = true)
    {
        if (string.IsNullOrWhiteSpace(directory))
        {
            return null;
        }

        string path = Path.Combine(directory, "vfx.json");
        if (!File.Exists(path))
        {
            return null;
        }

        try
        {
            return JsonSerializer.Deserialize(File.ReadAllBytes(path), VfxJsonContext.Default.VfxManifest);
        }
        catch (JsonException ex) when (reportMalformedToStderr)
        {
            Console.Error.WriteLine($"[Vfx] Ignoring malformed overlay manifest '{path}': {ex.Message}");
            return null;
        }
    }
}
