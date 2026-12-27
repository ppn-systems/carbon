// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Numerics;
using Carbon.Application.World.Hosting;
using Carbon.Application.World.Players;
using Carbon.Application.World.Storage;
using Carbon.Contracts.Common;
using Carbon.Economy.Crafting;
using Carbon.Economy.Vendor;
using Carbon.Items.Catalog;
using Carbon.Items.Containers;
using Carbon.Items.Crafting;

namespace Carbon.Application.World.Inventory;

/// <summary>
/// A recipe crafted into a bag at its station. What the bag is short of comes from the plain stacks of the chests in
/// reach (ADR-123). Called only under the world lock.
/// </summary>
internal sealed class BagCraft(CraftingVenueQuery venues, WorldTables tables, IWorldClock clock, NearbyGoods? storage = null)
{
    /// <summary>
    /// Crafts <paramref name="recipe"/> up to <paramref name="quantity"/> times (through the economy checkout when there is
    /// one). Fails with <see cref="OpStatus.OutOfRange"/> away from its station, or with the first craft's failure when
    /// nothing could be crafted.
    /// </summary>
    public OpStatus CraftLocked(PlayerState state, CraftingRecipe recipe, ushort quantity, Vector2 position, out int crafted)
    {
        ArgumentNullException.ThrowIfNull(state);
        ArgumentNullException.ThrowIfNull(recipe);
        crafted = 0;

        // recipes.json rules: the station must be nearby; character level gates both unlock and skill (no crafting
        // skills are tracked yet, so the character level stands in for the recipe's skill level).
        if (!venues.IsCraftingStationAvailable(recipe.Station, position))
        {
            return OpStatus.OutOfRange;
        }

        ItemRules rules = tables.ItemRules;
        CraftingCheckout? checkout = tables.Checkout;
        CraftContext context = new(recipe.Station, ushort.MaxValue, ushort.MaxValue);
        int bagLimit = Math.Min(PlayerInventoryLayout.BagLimit, state.Inventory.Capacity);
        ChestReach reach = default;
        if (storage is not null)
        {
            reach = storage.SearchFromStationLocked(state);
        }

        CraftOutcome firstFailure = CraftOutcome.Ok;
        int[] missing = storage is null ? [] : new int[recipe.Ingredients.Count];
        for (int q = 0; q < quantity; q++)
        {
            // Outputs, the fee and all-or-nothing are the bag craft's: it only asks the bag for what the bag pays.
            CraftingRecipe fromBag = storage is null ? recipe : SplitBetweenBagAndStorage(recipe, state.Inventory.Slots[..bagLimit], storage, in reach, missing);
            CraftOutcome result = checkout is not null
                ? checkout.TryCraft(state.Wallet, state.Inventory, recipe, context, clock.CurrentTick, bagLimit, fromBag)
                : RecipeMatcher.TryCraft(state.Inventory, fromBag, rules.ItemCatalog, context, bagLimit);
            if (!result.IsOk)
            {
                firstFailure = result;
                break;
            }

            for (int i = 0; !ReferenceEquals(fromBag, recipe) && i < missing.Length; i++)
            {
                if (missing[i] > 0)
                {
                    _ = storage!.TakeLocked(in reach, recipe.Ingredients[i].ItemId, missing[i]);
                }
            }

            crafted++;
        }

        return crafted == 0 ? firstFailure.Status : OpStatus.Ok;
    }

    private static CraftingRecipe SplitBetweenBagAndStorage(
        CraftingRecipe recipe, ReadOnlySpan<ItemSlot> bag, NearbyGoods goods, in ChestReach reach, int[] missing)
    {
        Span<int> stored = stackalloc int[recipe.Ingredients.Count];
        for (int i = 0; i < stored.Length; i++)
        {
            stored[i] = goods.CountLocked(in reach, recipe.Ingredients[i].ItemId);
        }

        return StorageSplit.ForBag(recipe, bag, stored, missing);
    }
}
