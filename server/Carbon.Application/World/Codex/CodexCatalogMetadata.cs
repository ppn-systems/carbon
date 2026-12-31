// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Collections.Generic;
using Carbon.Application.World.Players.Activities;
using Carbon.Creatures.Definitions;
using Carbon.Economy.Loot;
using Carbon.Items.Definitions;

namespace Carbon.Application.World.Codex;

/// <summary>
/// Precomputed immutable lookup tables for monster boss classification and
/// Tier-3 possible drop lists (without drop weights, in the order of <see cref="CodexDropOrder"/>) (ADR-079).
/// </summary>
internal sealed class CodexCatalogMetadata
{
    private readonly bool[] _isBossByArchetype = new bool[PlayerCodexState.MaxArchetypes];
    private readonly ushort[]?[] _possibleDropsByArchetype = new ushort[PlayerCodexState.MaxArchetypes][];

    /// <summary>Returns whether <paramref name="archetypeId"/> is a boss monster.</summary>
    public bool IsBoss(ushort archetypeId) =>
        archetypeId < _isBossByArchetype.Length && _isBossByArchetype[archetypeId];

    /// <summary>Returns the precomputed, ordered possible drop item IDs for <paramref name="archetypeId"/>, if any.</summary>
    public ushort[]? GetPossibleDrops(ushort archetypeId) =>
        archetypeId < _possibleDropsByArchetype.Length ? _possibleDropsByArchetype[archetypeId] : null;

    /// <summary>Rebuilds all lookup tables from the active config catalogs.</summary>
    public void Rebuild(MonsterCatalog? monsters, LootCatalog? loot, ItemCatalog? items)
    {
        Array.Clear(_isBossByArchetype);
        Array.Clear(_possibleDropsByArchetype);

        if (monsters is null)
        {
            return;
        }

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
                _isBossByArchetype[def.ArchetypeId] = true;
            }

            if (loot is not null && items is not null && !string.IsNullOrWhiteSpace(def.LootTableId) &&
                loot.TryGet(def.LootTableId, out LootTable? table) && table is not null)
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

                // The signature piece is listed like any other drop; its chance stays on the server.
                if (table.SignatureItemId is > 0U and <= ushort.MaxValue)
                {
                    _ = distinctDrops.Add((ushort)table.SignatureItemId);
                }

                if (distinctDrops.Count > 0)
                {
                    ushort[] sorted = [.. distinctDrops];
                    CodexDropOrder order = new(items, def.IsBoss ? table.SignatureItemId : 0U, def.IsBoss);
                    Array.Sort(sorted, order);
                    _possibleDropsByArchetype[def.ArchetypeId] = sorted;
                }
            }
        }
    }
}
