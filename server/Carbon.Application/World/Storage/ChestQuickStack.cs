// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Collections.Generic;
using Carbon.Application.World.Core;
using Carbon.Application.World.Players;
using Carbon.Application.World.Replication;
using Carbon.Contracts.Common;
using Carbon.Contracts.Maps.Building;
using Carbon.Items.Catalog;
using Carbon.Items.Containers;
using Carbon.Items.Storage;
using Carbon.Maps.Building.Storage;

namespace Carbon.Application.World.Storage;

/// <summary>
/// The quick stack (ADR-123): every bag stack outside the hotbar goes into the chests in reach that already hold its item.
/// Call under the world lock.
/// </summary>
internal sealed class ChestQuickStack(
    LivingPlayers living,
    NearbyChests nearby,
    ChestContents contents,
    ChestHalvesReader halves,
    WorldTables tables,
    BagReplicator replicator,
    Action<PlayerState> markInventoryDirty)
{
    private readonly LivingPlayers _living = living ?? throw new ArgumentNullException(nameof(living));
    private readonly NearbyChests _nearby = nearby ?? throw new ArgumentNullException(nameof(nearby));
    private readonly ChestContents _contents = contents ?? throw new ArgumentNullException(nameof(contents));
    private readonly ChestHalvesReader _halves = halves ?? throw new ArgumentNullException(nameof(halves));
    private readonly WorldTables _tables = tables ?? throw new ArgumentNullException(nameof(tables));
    private readonly BagReplicator _replicator = replicator ?? throw new ArgumentNullException(nameof(replicator));
    private readonly Action<PlayerState> _markInventoryDirty = markInventoryDirty ?? throw new ArgumentNullException(nameof(markInventoryDirty));
    private readonly List<ReachedChest> _reach = new(32);

    /// <summary>Stacks the bag of one player (synchronous form for the tick and tests).</summary>
    /// <param name="connectionId">Requesting player connection.</param>
    /// <param name="excludedSlots">Bag slots that stay, one bit each.</param>
    /// <param name="moved">Units moved.</param>
    public OpStatus RunLocked(ulong connectionId, ulong excludedSlots, out int moved)
    {
        moved = 0;
        if (!_living.TryGet(connectionId, out PlayerState? state, out _))
        {
            return OpStatus.Forbidden;
        }

        (int anchorX, int anchorY) = _nearby.TileOfLocked(state);
        ChestReach reach = _nearby.FindLocked(state, anchorX, anchorY, _reach);

        ItemRules rules = _tables.ItemRules;
        InventoryContainer bag = state.Inventory;
        Span<ItemSlot> before = stackalloc ItemSlot[bag.Slots.Length];
        bag.Slots.CopyTo(before);
        int limit = Math.Min(PlayerInventoryLayout.BagLimit, bag.Capacity);
        for (int c = 0; c < reach.Chests.Count; c++)
        {
            if (!_halves.TryGetHalves(reach.Chests[c].TileX, reach.Chests[c].TileY, StructureKind.WoodChest, out ChestHalves chest))
            {
                continue;
            }

            // A double chest is one chest: an item in either half takes the stack into both, an empty half included.
            ChestState primary = chest.Primary?.Clone() ?? new ChestState();
            ChestState? secondary = chest.Pair.IsDouble ? chest.Secondary?.Clone() ?? new ChestState() : null;
            ChestRow row = new(primary, secondary, chest.Pair.Capacity);
            int movedHere = 0;
            for (int slot = PlayerInventoryLayout.HotbarCount; slot < limit; slot++)
            {
                ItemSlot stack = bag.GetSlot(slot);
                if (stack.IsEmpty || (excludedSlots & (1UL << slot)) != 0 || !(Holds(primary, stack.ItemId) || Holds(secondary, stack.ItemId)))
                {
                    continue;
                }

                if (ChestSlotRules.PutFrom(bag, in row, byte.MaxValue, (ushort)slot, 0, 0, rules) == OpStatus.Ok)
                {
                    movedHere += stack.Quantity - bag.GetSlot(slot).Quantity;
                }
            }

            if (movedHere == 0)
            {
                continue;
            }

            moved += movedHere;
            _contents.Store(in chest, primary, secondary);
        }

        if (moved > 0)
        {
            _ = _replicator.Stage(state, before);

            _markInventoryDirty(state);
        }

        return OpStatus.Ok;
    }

    private static bool Holds(ChestState? chest, uint itemId)
    {
        if (chest is null)
        {
            return false;
        }

        ReadOnlySpan<StoredItemSlot> slots = chest.Slots;
        for (int i = 0; i < slots.Length; i++)
        {
            if (!slots[i].IsEmpty && slots[i].ItemId == itemId)
            {
                return true;
            }
        }

        return false;
    }
}
