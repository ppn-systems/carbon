// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Collections.Frozen;
using System.Collections.Generic;
using System.IO;
using System.Text.Json;

namespace Carbon.Configuration.Modding;

/// <summary>
/// Reads the optional <c>mods.json</c> toggle file disabling selected mod IDs (ADR-069).
/// </summary>
internal static class ModToggleReader
{
    public static FrozenSet<string> ReadDisabledIds(string modsDirectory)
    {
        string togglePath = Path.Combine(modsDirectory, ModPackDiscovery.ToggleFileName);
        if (!File.Exists(togglePath))
        {
            return FrozenSet<string>.Empty;
        }

        try
        {
            ModsToggleDocument? doc = JsonSerializer.Deserialize(File.ReadAllText(togglePath), ModdingJsonContext.Default.ModsToggleDocument);
            if (doc is null || doc.DisabledMods.Count == 0)
            {
                return FrozenSet<string>.Empty;
            }

            HashSet<string> disabled = new(StringComparer.Ordinal);
            for (int i = 0; i < doc.DisabledMods.Count; i++)
            {
                if (!string.IsNullOrWhiteSpace(doc.DisabledMods[i]))
                {
                    _ = disabled.Add(doc.DisabledMods[i].Trim());
                }
            }

            return disabled.Count == 0 ? FrozenSet<string>.Empty : disabled.ToFrozenSet(StringComparer.Ordinal);
        }
        catch (JsonException ex)
        {
            throw new InvalidDataException($"Invalid {ModPackDiscovery.ToggleFileName}: {ex.Message}", ex);
        }
    }
}
