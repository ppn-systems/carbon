// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Collections.Generic;
using Carbon.Combat.Statuses.Config;
using Carbon.Items.Catalog;
using Carbon.Items.Definitions;
using Carbon.Items.Enchanting;
using Carbon.Maps.Biomes;
using Carbon.Maps.Building.Structures;
using Carbon.Maps.Landmarks;

namespace Carbon.Desktop.Hud.Chat.Autocomplete;

/// <summary>
/// Collects and caches canonical command argument identifiers from engine and synced session catalogs
/// (<see cref="ItemCatalog"/>, <see cref="EnchantmentCatalog"/>, <see cref="StatusEffectCatalog"/>, and map enums)
/// without LINQ or per-frame allocations (ADR-065).
/// </summary>
internal static class CommandArgumentCatalog
{
    /// <summary>All valid <c>/locate</c> targets (functional POIs excluding <see cref="PointOfInterestKind.None"/> plus all biomes).</summary>
    internal static readonly string[] LocateTargets = BuildLocateTargets();

    /// <summary>Collects sorted canonical item codes from <paramref name="catalog"/> into <paramref name="destination"/>.</summary>
    internal static void CollectItemCodes(ItemCatalog catalog, List<string> destination)
    {
        ArgumentNullException.ThrowIfNull(catalog);
        ArgumentNullException.ThrowIfNull(destination);
        destination.Clear();
        ReadOnlySpan<ItemCatalogEntry> items = catalog.All;
        for (int i = 0; i < items.Length; i++)
        {
            string code = items[i].Code;
            if (!string.IsNullOrWhiteSpace(code))
            {
                destination.Add(code);
            }
        }

        destination.Sort(StringComparer.OrdinalIgnoreCase);
    }

    /// <summary>Collects sorted canonical enchantment codes from <paramref name="catalog"/> into <paramref name="destination"/>.</summary>
    internal static void CollectEnchantmentCodes(EnchantmentCatalog catalog, List<string> destination)
    {
        ArgumentNullException.ThrowIfNull(catalog);
        ArgumentNullException.ThrowIfNull(destination);
        destination.Clear();
        ReadOnlySpan<EnchantDefinition> enchantments = catalog.All;
        for (int i = 0; i < enchantments.Length; i++)
        {
            string code = enchantments[i].Code;
            if (!string.IsNullOrWhiteSpace(code))
            {
                destination.Add(code);
            }
        }

        destination.Sort(StringComparer.OrdinalIgnoreCase);
    }

    /// <summary>Collects sorted canonical status effect keys from <paramref name="catalog"/> into <paramref name="destination"/>.</summary>
    internal static void CollectStatusEffectKeys(StatusEffectCatalog catalog, List<string> destination)
    {
        ArgumentNullException.ThrowIfNull(catalog);
        ArgumentNullException.ThrowIfNull(destination);
        destination.Clear();
        IReadOnlyList<StatusEffectDefinition> effects = catalog.Effects;
        for (int i = 0; i < effects.Count; i++)
        {
            string key = effects[i].Key;
            if (!string.IsNullOrWhiteSpace(key))
            {
                destination.Add(key);
            }
        }

        destination.Sort(StringComparer.OrdinalIgnoreCase);
    }

    private static string[] BuildLocateTargets()
    {
        PointOfInterestKind[] pois = Enum.GetValues<PointOfInterestKind>();
        BiomeKind[] biomes = Enum.GetValues<BiomeKind>();
        List<string> names = new(pois.Length + biomes.Length);

        for (int i = 0; i < pois.Length; i++)
        {
            if (pois[i] != PointOfInterestKind.None)
            {
                names.Add(pois[i].ToString());
            }
        }

        for (int i = 0; i < biomes.Length; i++)
        {
            names.Add(biomes[i].ToString());
        }

        names.Add(nameof(StructureKind.CaveEntrance));
        names.Add(nameof(StructureKind.CaveExit));
        names.Sort(StringComparer.OrdinalIgnoreCase);
        return [.. names];
    }
}
