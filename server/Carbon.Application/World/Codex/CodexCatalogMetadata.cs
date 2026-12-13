// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Collections.Generic;
using Carbon.Creatures.Definitions;
using Carbon.Economy;
using Carbon.Economy.Loot;
using Carbon.Items.Catalog;
using Carbon.Items.Definitions;
using Carbon.Maps.Biomes;

namespace Carbon.Application.World.Codex;

/// <summary>
/// Precomputed immutable lookup tables for monster boss/cavern classification,
/// Tier-3 possible drop lists (without drop weights), and consumable item flags (ADR-079).
/// </summary>
internal sealed class CodexCatalogMetadata
{
    private readonly bool[] _isBossByArchetype = new bool[PlayerCodexState.MaxArchetypes];
    private readonly bool[] _isCavernByArchetype = new bool[PlayerCodexState.MaxArchetypes];
    private readonly byte[] _bossBitByArchetype = new byte[PlayerCodexState.MaxArchetypes];
    private readonly ushort[]?[] _possibleDropsByArchetype = new ushort[PlayerCodexState.MaxArchetypes][];
    private readonly bool[] _isConsumableByItem = new bool[PlayerCodexState.MaxBitsetItems];

    /// <summary>Returns whether <paramref name="archetypeId"/> is a boss monster.</summary>
    public bool IsBoss(ushort archetypeId) =>
        archetypeId < _isBossByArchetype.Length && _isBossByArchetype[archetypeId];

    /// <summary>Returns whether <paramref name="archetypeId"/> inhabits the Cavern biome.</summary>
    public bool IsCavern(ushort archetypeId) =>
        archetypeId < _isCavernByArchetype.Length && _isCavernByArchetype[archetypeId];

    /// <summary>Returns the bit index (<c>0..30</c>) assigned to a boss archetype.</summary>
    public byte GetBossBit(ushort archetypeId) =>
        archetypeId < _bossBitByArchetype.Length ? _bossBitByArchetype[archetypeId] : (byte)0;

    /// <summary>Returns the precomputed sorted possible drop item IDs for <paramref name="archetypeId"/>, if any.</summary>
    public ushort[]? GetPossibleDrops(ushort archetypeId) =>
        archetypeId < _possibleDropsByArchetype.Length ? _possibleDropsByArchetype[archetypeId] : null;

    /// <summary>Returns whether <paramref name="itemId"/> is a consumable or food item.</summary>
    public bool IsConsumable(uint itemId) =>
        itemId < _isConsumableByItem.Length && _isConsumableByItem[itemId];

    /// <summary>Rebuilds all lookup tables from the active config catalogs.</summary>
    public void Rebuild(MonsterCatalog? monsters, GameEconomy? economy, ItemCatalog? items)
    {
        Array.Clear(_isBossByArchetype);
        Array.Clear(_isCavernByArchetype);
        Array.Clear(_bossBitByArchetype);
        Array.Clear(_possibleDropsByArchetype);
        Array.Clear(_isConsumableByItem);

        if (items is not null)
        {
            ReadOnlySpan<ItemCatalogEntry> allItems = items.All;
            for (int i = 0; i < allItems.Length; i++)
            {
                ItemCatalogEntry entry = allItems[i];
                if (entry.Id < PlayerCodexState.MaxBitsetItems && entry.Category == ItemCategory.Consumable)
                {
                    _isConsumableByItem[entry.Id] = true;
                }
            }
        }

        if (monsters is null)
        {
            return;
        }

        byte nextBossBit = 0;
        ReadOnlySpan<MonsterDefinition> defs = monsters.Definitions;
        for (int i = 0; i < defs.Length; i++)
        {
            MonsterDefinition def = defs[i];
            if (def.ArchetypeId == 0 || def.ArchetypeId >= PlayerCodexState.MaxArchetypes)
            {
                continue;
            }

            if (def.IsBoss)
            {
                if (!_isBossByArchetype[def.ArchetypeId] && nextBossBit < 31)
                {
                    _bossBitByArchetype[def.ArchetypeId] = nextBossBit++;
                }

                _isBossByArchetype[def.ArchetypeId] = true;
            }

            for (int b = 0; b < def.PreferredBiomes.Count; b++)
            {
                if (def.PreferredBiomes[b] == BiomeKind.Cavern)
                {
                    _isCavernByArchetype[def.ArchetypeId] = true;
                    break;
                }
            }

            if (economy is not null && !string.IsNullOrWhiteSpace(def.LootTableId) &&
                economy.Loot.TryGet(def.LootTableId, out LootTable? table) && table is not null)
            {
                HashSet<ushort> distinctDrops = [];
                ReadOnlySpan<LootEntry> guaranteed = table.Guaranteed;
                for (int g = 0; g < guaranteed.Length; g++)
                {
                    if (guaranteed[g].ItemId is > 0U and <= ushort.MaxValue)
                    {
                        _ = distinctDrops.Add((ushort)guaranteed[g].ItemId);
                    }
                }

                ReadOnlySpan<LootEntry> weighted = table.Weighted;
                for (int w = 0; w < weighted.Length; w++)
                {
                    if (weighted[w].ItemId is > 0U and <= ushort.MaxValue)
                    {
                        _ = distinctDrops.Add((ushort)weighted[w].ItemId);
                    }
                }

                if (distinctDrops.Count > 0)
                {
                    ushort[] sorted = [.. distinctDrops];
                    Array.Sort(sorted);
                    _possibleDropsByArchetype[def.ArchetypeId] = sorted;
                }
            }
        }
    }
}
