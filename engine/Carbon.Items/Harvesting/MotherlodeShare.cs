// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Numerics;
using Carbon.Items.Catalog;
using Carbon.Items.Catalog.Tools;
using Carbon.Items.Containers;
using Carbon.Items.Definitions;
using Carbon.Maps.Data;
using Carbon.Maps.Props;
using Carbon.Primitives.Random;

namespace Carbon.Items.Harvesting;

/// <summary>
/// What one of the crew gets when a stage of a motherlode breaks (ADR-194 D8): as much as so many common veins of its ore,
/// each with its own roll of the vein's bonus and of the harvester's yield lines. The rolls are keyed by the tick, the
/// lode and the harvester (ADR-026), so no two of a crew share a roll and a larger crew takes nothing from anybody.
/// </summary>
public static class MotherlodeShare
{
    /// <summary>The most stacks one share holds.</summary>
    public const int MaxDrops = 3;

    /// <summary>Writes to <paramref name="drops"/> the stacks of one share: the ore, the vein's bonus, a rare find.</summary>
    /// <param name="rules">Item tables the drop codes resolve against.</param>
    /// <param name="harvest">The harvest table.</param>
    /// <param name="ore">The vein the lode is made of.</param>
    /// <param name="veins">How many veins' worth the share is.</param>
    /// <param name="harvester">Who gets it.</param>
    /// <param name="key">The secret key of <paramref name="tick"/>.</param>
    /// <param name="tick">The tick of the strike.</param>
    /// <param name="lode">A number of the lode and of the stage that broke.</param>
    /// <param name="drops">At least <see cref="MaxDrops"/> entries.</param>
    public static HarvestYield Resolve(
        ItemRules rules,
        PropHarvestTable harvest,
        MapPropKind ore,
        int veins,
        in Harvester harvester,
        GameplayKey key,
        ulong tick,
        ulong lode,
        Span<HarvestDrop> drops)
    {
        ArgumentNullException.ThrowIfNull(rules);
        ArgumentNullException.ThrowIfNull(harvest);
        ItemSlot drop = PropHarvestDropResolver.ResolveDrop(rules, harvest, ore, out uint experience);
        if (drop.IsEmpty)
        {
            return default;
        }

        DeterministicRandom random = key.CreateRandom(GameplayDomain.Motherlode, tick, harvester.NetworkId, lode);
        int quantity = 0;
        int bonusQuantity = 0;
        uint bonusItem = 0U;
        int finds = 0;
        for (int vein = 0; vein < veins; vein++)
        {
            quantity += drop.Quantity;
            quantity += random.NextFloat() < harvester.BonusYieldChance ? 1 : 0;
            finds += random.NextFloat() < harvester.RareFindChance ? 1 : 0;
            ItemSlot bonus = PropHarvestDropResolver.ResolveBonusDrop(rules, harvest, ore, random.NextFloat());
            if (!bonus.IsEmpty)
            {
                bonusItem = bonus.ItemId;
                bonusQuantity += bonus.Quantity;
            }
        }

        float extra = quantity * Math.Max(0f, harvester.YieldMultiplier - 1f);
        quantity += (int)extra + (random.NextFloat() < extra - (int)extra ? 1 : 0);

        int count = 0;
        drops[count++] = new HarvestDrop(drop with { Quantity = quantity }, Vector2.Zero);
        if (bonusQuantity > 0)
        {
            drops[count++] = new HarvestDrop(new ItemSlot(bonusItem, bonusQuantity), new Vector2(6f, 4f));
        }

        if (finds > 0 && rules.ItemCatalog.TryGetByCode(PropYield.ArcaneDustCode, out ItemCatalogEntry? dust))
        {
            drops[count++] = new HarvestDrop(new ItemSlot(dust.Id, finds), new Vector2(0f, -6f));
        }

        return new HarvestYield(count, experience * (uint)veins);
    }
}
