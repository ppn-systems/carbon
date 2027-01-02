// Copyright (c) 2026 PPN Systems. All rights reserved.

using System.Collections.Generic;
using Carbon.Application.World.Combat;
using Carbon.Application.World.Core;
using Carbon.Application.World.Tower;

namespace Carbon.Application.World.Hosting;

/// <summary>The part of a reload that changes the rules of skills, the economy and the items. Call under the world lock.</summary>
internal sealed class RulesReload(
    WorldTables tables,
    EnchantStrikeHooks enchantHooks,
    IReadOnlyDictionary<string, ushort> archetypeByMonsterId,
    TowerLedger tower)
{
    /// <summary>The economy's absence keeps the item rules; skills that are <see langword="null"/> stay.</summary>
    public void ApplyLocked(WorldCatalogSnapshot snapshot)
    {
        if (snapshot.Skills is not null)
        {
            tables.SwapSkills(snapshot.Skills);
        }

        tables.SwapEconomy(snapshot.Economy);
        // The pay comes from the table the keeper's window shows.
        tower.Use(tables.Tower);
        enchantHooks.Configure(tables.ItemRules, archetypeByMonsterId);
    }
}
