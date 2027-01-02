// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Collections.Frozen;
using System.Collections.Generic;

namespace Carbon.Configuration.Merging;

/// <summary>
/// Default Carbon schema merge policy mapping each authoritative config array property to its identity key
/// (ADR-069).
/// </summary>
public sealed class DefaultMergeKeyPolicy : IMergeKeyPolicy
{
    private static readonly FrozenDictionary<string, ArrayKeySelector> s_byPropertyName = BuildPropertyMap();
    private static readonly ArrayKeySelector s_foodRootSelector = ArrayKeySelector.ByProperty("itemId");
    private static readonly ArrayKeySelector s_spawnEntrySelector = ArrayKeySelector.ByProperty("monster");

    /// <summary>Gets the immutable shared default policy instance.</summary>
    public static DefaultMergeKeyPolicy Instance { get; } = new();

    private DefaultMergeKeyPolicy()
    {
    }

    /// <inheritdoc />
    public bool TryResolveArrayKey(
        string documentName,
        string? parentPropertyName,
        string? propertyName,
        out ArrayKeySelector selector)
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
            parentPropertyName is "spawnTables" or "waterSpawnTables" or "lake")
        {
            selector = s_spawnEntrySelector;
            return true;
        }

        return s_byPropertyName.TryGetValue(propertyName, out selector);
    }

    private static FrozenDictionary<string, ArrayKeySelector> BuildPropertyMap()
    {
        ArrayKeySelector idOrCode = ArrayKeySelector.Fallback("id", "code");
        ArrayKeySelector singleId = ArrayKeySelector.ByProperty("id");
        ArrayKeySelector keyOrId = ArrayKeySelector.Fallback("key", "id");

        Dictionary<string, ArrayKeySelector> map = new(StringComparer.Ordinal)
        {
            ["items"] = idOrCode,
            ["skills"] = idOrCode,
            ["recipes"] = idOrCode,
            ["races"] = idOrCode,
            ["wedges"] = idOrCode,
            ["monsters"] = singleId,
            ["tables"] = singleId,
            ["profiles"] = singleId,
            ["families"] = singleId,
            ["bags"] = ArrayKeySelector.ByProperty("item"),
            ["fuels"] = ArrayKeySelector.ByProperty("item"),
            ["effects"] = keyOrId,
            ["enchants"] = keyOrId,
            ["monsterProcs"] = ArrayKeySelector.Composite("monster", "effect"),
            ["structures"] = ArrayKeySelector.Fallback("id", "type"),
            ["worlds"] = ArrayKeySelector.ByProperty("worldId"),
            ["npcs"] = ArrayKeySelector.Fallback("archetypeId", "code"),
            ["spawnTables"] = ArrayKeySelector.ByProperty("biome"),
            ["waterSpawnTables"] = ArrayKeySelector.ByProperty("tier"),
            ["landBossLairs"] = ArrayKeySelector.ByProperty("monster"),
        };

        return map.ToFrozenDictionary(StringComparer.Ordinal);
    }
}
