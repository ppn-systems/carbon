// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Collections.Generic;
using Carbon.Application.World.Hosting;
using Carbon.Application.World.Players;
using Carbon.Items.Catalog;
using Carbon.Items.Definitions;
using Carbon.Maps.Building.Storage;
using Carbon.Maps.Building.Structures;

namespace Carbon.Application.World.Storage;

/// <summary>
/// The plain goods in the chests in reach, counted and taken by crafting and building (ADR-123). The chests found are good
/// until the next search. Call under the world lock.
/// </summary>
internal sealed class NearbyGoods(
    NearbyChests nearby,
    ChestContents contents,
    ChestHalvesReader halves,
    WorldTables tables,
    Action<PlayerState> markInventoryDirty)
{
    private readonly NearbyChests _nearby = nearby ?? throw new ArgumentNullException(nameof(nearby));
    private readonly ChestContents _contents = contents ?? throw new ArgumentNullException(nameof(contents));
    private readonly ChestHalvesReader _halves = halves ?? throw new ArgumentNullException(nameof(halves));
    private readonly WorldTables _tables = tables ?? throw new ArgumentNullException(nameof(tables));
    private readonly Action<PlayerState> _markInventoryDirty = markInventoryDirty ?? throw new ArgumentNullException(nameof(markInventoryDirty));
    private readonly List<ReachedChest> _found = new(32);

    /// <summary>Finds the chests for work at a station in the player's reach.</summary>
    public ChestReach SearchFromStationLocked(PlayerState state)
    {
        (int anchorX, int anchorY) = _nearby.StationAnchorLocked(state);
        return _nearby.FindLocked(state, anchorX, anchorY, _found);
    }

    /// <summary>Finds the chests for work at a site: the tile a Storeroom chest is measured from.</summary>
    public ChestReach SearchFromSiteLocked(PlayerState state, int siteX, int siteY) => _nearby.FindLocked(state, siteX, siteY, _found);

    /// <summary>Gets how many plain units of the item the chests found hold.</summary>
    public int CountLocked(in ChestReach reach, uint itemId)
    {
        ItemRules rules = _tables.ItemRules;
        long total = 0;
        for (int c = 0; c < reach.Chests.Count; c++)
        {
            if (_halves.TryGetContents(reach.Chests[c].TileX, reach.Chests[c].TileY, out ChestState? chest))
            {
                ReadOnlySpan<StoredItemSlot> slots = chest!.Slots;
                for (int i = 0; i < slots.Length; i++)
                {
                    if (slots[i].ItemId == itemId && IsPlain(in slots[i], rules))
                    {
                        total += slots[i].Quantity;
                    }
                }
            }
        }

        return (int)Math.Min(total, int.MaxValue);
    }

    /// <summary>Adds the plain units of every item in the chests found to <paramref name="totals"/>.</summary>
    public void AddTotalsLocked(in ChestReach reach, Dictionary<ushort, long> totals)
    {
        ItemRules rules = _tables.ItemRules;
        for (int c = 0; c < reach.Chests.Count; c++)
        {
            if (!_halves.TryGetContents(reach.Chests[c].TileX, reach.Chests[c].TileY, out ChestState? chest))
            {
                continue;
            }

            ReadOnlySpan<StoredItemSlot> slots = chest!.Slots;
            for (int i = 0; i < slots.Length; i++)
            {
                if (IsPlain(in slots[i], rules))
                {
                    totals[slots[i].ItemId] = totals.GetValueOrDefault(slots[i].ItemId) + slots[i].Quantity;
                }
            }
        }
    }

    /// <summary>
    /// Removes up to <paramref name="quantity"/> plain units of the item from the chests found, nearest first, and marks
    /// their player as having exchanged with a chunk, so both are saved together.
    /// </summary>
    /// <returns>Units removed.</returns>
    public int TakeLocked(in ChestReach reach, uint itemId, int quantity)
    {
        ItemRules rules = _tables.ItemRules;
        int left = quantity;
        for (int c = 0; c < reach.Chests.Count && left > 0; c++)
        {
            int tileX = reach.Chests[c].TileX;
            int tileY = reach.Chests[c].TileY;
            if (!_halves.TryGetHalves(tileX, tileY, StructureKind.WoodChest, out ChestHalves chest))
            {
                continue;
            }

            bool second = chest.Pair.IsDouble && tileX == chest.Pair.SecondaryX && tileY == chest.Pair.SecondaryY;
            ChestState? half = second ? chest.Secondary : chest.Primary;
            ChestState? working = null;
            for (int i = 0; half is not null && i < ChestState.SlotCount && left > 0; i++)
            {
                StoredItemSlot slot = half.GetSlot(i);
                if (slot.ItemId != itemId || !IsPlain(in slot, rules))
                {
                    continue;
                }

                working ??= half.Clone();
                int taken = Math.Min(left, slot.Quantity);
                left -= taken;
                working.SetSlot(i, slot.Quantity > taken ? slot with { Quantity = slot.Quantity - taken } : StoredItemSlot.Empty);
            }

            if (working is not null)
            {
                _contents.Store(in chest, second ? null : working, second ? working : null);
            }
        }

        if (left < quantity)
        {
            _markInventoryDirty(reach.Owner);
        }

        return quantity - left;
    }

    // Plain goods without durability loss: nothing a craft would destroy without saying so.
    private static bool IsPlain(in StoredItemSlot slot, ItemRules rules) =>
        !slot.IsEmpty &&
        slot.IsPlain &&
        (!rules.Items.TryGet(slot.ItemId, out ItemArchetype? def) || def.MaxDurability <= 0f || slot.Durability >= def.MaxDurability);
}
