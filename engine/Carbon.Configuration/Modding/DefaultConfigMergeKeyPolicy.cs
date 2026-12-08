// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Collections.Frozen;
using System.Collections.Generic;

namespace Carbon.Configuration.Modding;

/// <summary>
/// Default Carbon schema merge policy mapping each authoritative config array property to its identity key
/// (ADR-069).
/// </summary>
public sealed class DefaultConfigMergeKeyPolicy : IConfigMergeKeyPolicy
{
    private static readonly FrozenDictionary<string, JsonArrayKeySelector> s_byPropertyName = BuildPropertyMap();
    private static readonly JsonArrayKeySelector s_foodRootSelector = JsonArrayKeySelector.ByProperty("itemId");
    private static readonly JsonArrayKeySelector s_spawnEntrySelector = JsonArrayKeySelector.ByProperty("monster");

    /// <summary>Gets the immutable shared default policy instance.</summary>
    public static DefaultConfigMergeKeyPolicy Instance { get; } = new();

    private DefaultConfigMergeKeyPolicy()
    {
    }

    /// <inheritdoc />
    public bool TryResolveArrayKey(
        string documentName,
        string? parentPropertyName,
        string? propertyName,
        out JsonArrayKeySelector selector)
    {
        if (propertyName is null)
        {
            if (string.Equals(documentName, "food", StringComparison.Ordinal))
            {
                selector = s_foodRootSelector;
                return true;
            }

            selector = default;
            return false;
        }

        if (string.Equals(propertyName, "entries", StringComparison.Ordinal) &&
            parentPropertyName is "spawnTables" or "waterSpawnTables")
        {
            selector = s_spawnEntrySelector;
            return true;
        }

        return s_byPropertyName.TryGetValue(propertyName, out selector);
    }

    private static FrozenDictionary<string, JsonArrayKeySelector> BuildPropertyMap()
    {
        JsonArrayKeySelector idOrCode = JsonArrayKeySelector.Fallback("id", "code");
        JsonArrayKeySelector singleId = JsonArrayKeySelector.ByProperty("id");
        JsonArrayKeySelector keyOrId = JsonArrayKeySelector.Fallback("key", "id");

        Dictionary<string, JsonArrayKeySelector> map = new(StringComparer.Ordinal)
        {
            ["items"] = idOrCode,
            ["skills"] = idOrCode,
            ["recipes"] = idOrCode,
            ["races"] = idOrCode,
            ["monsters"] = singleId,
            ["tables"] = singleId,
            ["profiles"] = singleId,
            ["families"] = singleId,
            ["fuels"] = JsonArrayKeySelector.Fallback("itemCode", "id"),
            ["effects"] = keyOrId,
            ["enchants"] = keyOrId,
            ["monsterProcs"] = JsonArrayKeySelector.Composite("monster", "effect"),
            ["structures"] = JsonArrayKeySelector.Fallback("id", "type"),
            ["worlds"] = JsonArrayKeySelector.ByProperty("worldId"),
            ["npcs"] = JsonArrayKeySelector.Fallback("archetypeId", "code"),
            ["spawnTables"] = JsonArrayKeySelector.ByProperty("biome"),
            ["waterSpawnTables"] = JsonArrayKeySelector.ByProperty("tier"),
            ["landBossLairs"] = JsonArrayKeySelector.Fallback("boss", "id"),
        };

        return map.ToFrozenDictionary(StringComparer.Ordinal);
    }
}
