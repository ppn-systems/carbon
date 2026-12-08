// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.IO;

namespace Carbon.Configuration.Modding;

/// <summary>
/// Declarative <c>mod.json</c> descriptor for a community mod pack (ADR-069).
/// </summary>
public sealed class ModManifest
{
    /// <summary>Unique snake_case mod identifier (<c>[a-z0-9_]{2,48}</c>).</summary>
    public string Id { get; set; } = string.Empty;

    /// <summary>Human-readable mod display name.</summary>
    public string Name { get; set; } = string.Empty;

    /// <summary>Mod semantic version string (e.g. <c>1.0.0</c>).</summary>
    public string Version { get; set; } = "1.0.0";

    /// <summary>Target Carbon modding API version (default <c>1.0</c>).</summary>
    public string CarbonApiVersion { get; set; } = "1.0";

    /// <summary>Optional list of mod authors.</summary>
    public string[] Authors { get; set; } = [];

    /// <summary>Short summary shown in <c>/mods</c> and tooltips.</summary>
    public string Description { get; set; } = string.Empty;

    /// <summary>Tie-break load priority (smaller loads earlier, overlaid by later packs).</summary>
    public int LoadOrder { get; set; }

    /// <summary>Optional IDs of mods that must load before this pack.</summary>
    public string[] Dependencies { get; set; } = [];

    /// <summary>Whether the mod pack is active (can be overridden by <c>mods/mods.json</c>).</summary>
    public bool Enabled { get; set; } = true;

    /// <summary>Validates required fields and strict lower_snake ID format.</summary>
    /// <exception cref="InvalidDataException">Thrown when any manifest constraint fails.</exception>
    public void Validate()
    {
        if (!IsValidId(this.Id))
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

        for (int i = 0; i < this.Dependencies.Length; i++)
        {
            string dep = this.Dependencies[i];
            if (!IsValidId(dep) || string.Equals(dep, this.Id, StringComparison.Ordinal))
            {
                throw new InvalidDataException($"Mod '{this.Id}' has invalid dependency '{dep}'.");
            }
        }
    }

    /// <summary>Returns <see langword="true"/> when <paramref name="id"/> matches <c>[a-z0-9_]{2,48}</c>.</summary>
    public static bool IsValidId(string? id)
    {
        if (string.IsNullOrEmpty(id) || id.Length is < 2 or > 48)
        {
            return false;
        }

        for (int i = 0; i < id.Length; i++)
        {
            char c = id[i];
            if (!((c is >= 'a' and <= 'z') || (c is >= '0' and <= '9') || c == '_'))
            {
                return false;
            }
        }

        return true;
    }
}
