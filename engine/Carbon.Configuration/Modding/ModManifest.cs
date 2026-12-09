// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Text.Json;
using System.Text.Json.Serialization;

namespace Carbon.Configuration.Modding;

/// <summary>
/// Declarative <c>mod.json</c> descriptor for a community mod pack (ADR-069).
/// </summary>
public sealed class ModManifest
{
    /// <summary>Current Carbon community modding API version supported by this build.</summary>
    public const string CurrentCarbonApiVersion = "1.0";

    /// <summary>Unique snake_case mod identifier (<c>[a-z0-9_]{2,48}</c>).</summary>
    [JsonInclude]
    public string Id { get; internal set; } = string.Empty;

    /// <summary>Human-readable mod display name.</summary>
    [JsonInclude]
    public string Name { get; internal set; } = string.Empty;

    /// <summary>Mod semantic version string (e.g. <c>1.0.0</c>).</summary>
    [JsonInclude]
    public string Version { get; internal set; } = "1.0.0";

    /// <summary>Target Carbon modding API version (default <c>1.0</c>).</summary>
    [JsonInclude]
    public string CarbonApiVersion { get; internal set; } = "1.0";

    /// <summary>Optional list of mod authors.</summary>
    [JsonInclude]
    public string[] Authors { get; internal set; } = [];

    /// <summary>Short summary shown in <c>/mods</c> and tooltips.</summary>
    [JsonInclude]
    public string Description { get; internal set; } = string.Empty;

    /// <summary>Tie-break load priority (smaller loads earlier, overlaid by later packs).</summary>
    [JsonInclude]
    public int LoadOrder { get; internal set; }

    /// <summary>Optional IDs of mods that must load before this pack.</summary>
    [JsonInclude]
    public string[] Dependencies { get; internal set; } = [];

    /// <summary>Whether the mod pack is active (can be overridden by <c>mods/mods.json</c>).</summary>
    [JsonInclude]
    public bool Enabled { get; internal set; } = true;

    /// <summary>Validates required fields and strict lower_snake ID format.</summary>
    /// <exception cref="InvalidDataException">Thrown when any manifest constraint fails.</exception>
    public void Validate()
    {
        if (!ModId.IsValid(this.Id))
        {
            throw new InvalidDataException($"Mod id '{this.Id}' must be 2..48 chars matching [a-z0-9_].");
        }

        if (string.IsNullOrWhiteSpace(this.Name))
        {
            throw new InvalidDataException($"Mod '{this.Id}' must declare a non-empty name.");
        }

        if (string.IsNullOrWhiteSpace(this.Version))
        {
            throw new InvalidDataException($"Mod '{this.Id}' must declare a non-empty version.");
        }

        if (this.Dependencies is null)
        {
            throw new InvalidDataException($"Mod '{this.Id}' has null dependencies array.");
        }

        HashSet<string>? seenDeps = this.Dependencies.Length > 1 ? new(StringComparer.Ordinal) : null;
        for (int i = 0; i < this.Dependencies.Length; i++)
        {
            string dep = this.Dependencies[i];
            if (!ModId.IsValid(dep) || string.Equals(dep, this.Id, StringComparison.Ordinal))
            {
                throw new InvalidDataException($"Mod '{this.Id}' has invalid dependency '{dep}'.");
            }

            if (seenDeps is not null && !seenDeps.Add(dep))
            {
                throw new InvalidDataException($"Mod '{this.Id}' declares duplicate dependency '{dep}'.");
            }
        }
    }

    /// <summary>Returns <see langword="true"/> when <paramref name="id"/> matches <c>[a-z0-9_]{2,48}</c>.</summary>
    public static bool IsValidId(string? id) => ModId.IsValid(id);

    /// <summary>
    /// Returns <see langword="true"/> when <paramref name="apiVersion"/> targets the supported Carbon modding API
    /// major/minor version (<c>1.0</c>).
    /// </summary>
    public static bool IsSupportedApiVersion(string? apiVersion)
    {
        if (string.IsNullOrWhiteSpace(apiVersion))
        {
            return false;
        }

        string trimmed = apiVersion.Trim();
        int dot = trimmed.IndexOf('.', StringComparison.Ordinal);
        if (dot <= 0 || dot >= trimmed.Length - 1 || trimmed.AsSpan(dot + 1).IndexOf('.') >= 0)
        {
            return false;
        }

        return int.TryParse(trimmed.AsSpan(0, dot), NumberStyles.None, CultureInfo.InvariantCulture, out int major)
            && int.TryParse(trimmed.AsSpan(dot + 1), NumberStyles.None, CultureInfo.InvariantCulture, out int minor)
            && major == 1
            && minor == 0;
    }

    /// <summary>Deserializes and validates a <c>mod.json</c> manifest using Native-AOT JSON metadata (ADR-069).</summary>
    public static ModManifest LoadFromJson(string json, string sourceName = "mod.json")
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(json);
        ModManifest manifest;
        try
        {
            manifest = JsonSerializer.Deserialize(json, ModdingJsonContext.Default.ModManifest)
                ?? throw new InvalidDataException($"Mod manifest '{sourceName}' deserialized to null.");
        }
        catch (JsonException ex)
        {
            throw new InvalidDataException($"Malformed mod manifest '{sourceName}': {ex.Message}", ex);
        }

        manifest.Validate();
        return manifest;
    }
}
