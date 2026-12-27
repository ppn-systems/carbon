// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Collections.Generic;
using Carbon.Desktop.Abstractions.World;
using Carbon.Items.Catalog;
using Carbon.Items.Containers;
using Carbon.Items.Crafting;

namespace Carbon.Desktop.Hud.Crafting;

/// <summary>
/// Plans recipes against the bag, the chests in reach, the gold and the station. A recipe is planned again only when one of
/// them changed, so the rows of an open window cost nothing while nothing happens.
/// </summary>
internal sealed class CraftPlanner
{
    private readonly CraftingStationProbe _station = new();
    private readonly InventoryContainer _scratch = new(PlayerInventoryLayout.TotalCapacity);
    private readonly Dictionary<uint, ((CraftingRecipe Recipe, int Bag, long Gold, long Fee, bool InReach, int Storage) Key, CraftPlan Plan)> _plans = new(256);

    /// <summary>A number that changes with what the slots hold.</summary>
    public static int Stamp(ReadOnlySpan<ItemSlot> slots)
    {
        HashCode stamp = default;
        for (int i = 0; i < slots.Length; i++)
        {
            stamp.Add(slots[i].ItemId);
            stamp.Add(slots[i].Quantity);
        }

        return stamp.ToHashCode();
    }

    /// <summary>Gets whether <paramref name="station"/> serves the player where they stand.</summary>
    public bool IsStationInReach(IWorldReadModel world, CraftingStation station) => _station.IsInReach(world, station);

    public CraftOutlook Outlook(IWorldReadModel world, ReadOnlySpan<ItemSlot> slots, CraftingRecipe recipe)
    {
        ArgumentNullException.ThrowIfNull(world);
        ArgumentNullException.ThrowIfNull(recipe);
        bool inReach = _station.IsInReach(world, recipe.Station);
        bool feeKnown = world.Items.TryGetCraftingFee(recipe, out long fee);
        (CraftingRecipe, int, long, long, bool, int) key = (recipe, Stamp(slots), world.LocalPlayerGold, fee, inReach, world.StorageRevision);
        if (!_plans.TryGetValue(recipe.Id, out ((CraftingRecipe, int, long, long, bool, int) Key, CraftPlan Plan) planned) || planned.Key != key)
        {
            planned = (key, CraftPlan.Compute(_scratch, slots, recipe, world.Items.Rules.ItemCatalog, world.LocalPlayerGold, fee, inReach, world));
            _plans[recipe.Id] = planned;
        }

        return new CraftOutlook(planned.Plan, inReach, fee, feeKnown);
    }
}
