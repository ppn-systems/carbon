// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Collections.Generic;
using Carbon.Application.World.Hosting;
using Carbon.Application.World.Players;
using Carbon.Application.World.Replication;
using Carbon.Application.World.Replication.Messages;
using Carbon.Contracts.Common;
using Carbon.Contracts.Items;
using Carbon.Items.Catalog;
using Carbon.Items.Containers;
using Carbon.Items.Smelting;
using Carbon.Maps.Building.Furnaces;
using Carbon.Maps.Data;
using Carbon.Maps.Streaming;

namespace Carbon.Application.World.Smelting;

/// <summary>
/// The hand that moves a stack between a player's bag and a furnace slot (ADR-053). What fits where is
/// <see cref="FurnaceSlots"/>'s rule; a refused transfer changes nothing. Call under the world lock.
/// </summary>
internal sealed class FurnaceHand(
    FurnaceReach reach,
    FurnaceSpill spill,
    BurningFurnaces burning,
    FurnaceChanges changes,
    WorldTables tables,
    OutboundTickBuffer outbound,
    Action<PlayerState> markInventoryDirty)
{
    private readonly FurnaceReach _reach = reach ?? throw new ArgumentNullException(nameof(reach));
    private readonly FurnaceSpill _spill = spill ?? throw new ArgumentNullException(nameof(spill));
    private readonly BurningFurnaces _burning = burning ?? throw new ArgumentNullException(nameof(burning));
    private readonly FurnaceChanges _changes = changes ?? throw new ArgumentNullException(nameof(changes));
    private readonly WorldTables _tables = tables ?? throw new ArgumentNullException(nameof(tables));
    private readonly OutboundTickBuffer _outbound = outbound ?? throw new ArgumentNullException(nameof(outbound));
    private readonly Action<PlayerState> _markInventoryDirty = markInventoryDirty ?? throw new ArgumentNullException(nameof(markInventoryDirty));
    private readonly List<(ushort SlotIndex, ItemSlot Slot)> _modified = new(8);

    /// <summary>
    /// Moves items between the bag and a furnace slot (synchronous form for the tick and tests). Call under the world lock.
    /// </summary>
    /// <param name="connectionId">Requesting player connection.</param>
    /// <param name="tileX">World tile X of the furnace.</param>
    /// <param name="tileY">World tile Y of the furnace.</param>
    /// <param name="slot">The furnace slot.</param>
    /// <param name="take">Whether to take into the bag.</param>
    /// <param name="bagSlot">The bag slot to put from.</param>
    /// <param name="quantity">Units to move; 0 moves the whole stack.</param>
    /// <param name="expectedItemId">Item id the client saw in the source slot.</param>
    /// <returns>The outcome.</returns>
    public OpStatus TransferLocked(ulong connectionId, int tileX, int tileY, FurnaceSlot slot, bool take, ushort bagSlot, ushort quantity, ushort expectedItemId)
    {
        OpStatus status = _reach.Resolve(connectionId, tileX, tileY, out PlayerState? state, out ChunkDelta? delta, out FurnaceState furnace);
        if (status != OpStatus.Ok)
        {
            return status;
        }

        ItemRules rules = _tables.ItemRules;
        SmeltingTable table = rules.RecipeCatalog.Smelting;
        InventoryContainer bag = state!.Inventory;
        ReadOnlySpan<ItemSlot> live = bag.Slots;
        Span<ItemSlot> before = stackalloc ItemSlot[live.Length];
        live.CopyTo(before);

        status = take
            ? TakeInto(bag, ref furnace, slot, quantity, expectedItemId, rules)
            : PutFrom(bag, ref furnace, slot, bagSlot, quantity, expectedItemId, rules, table);
        if (status != OpStatus.Ok)
        {
            return status;
        }

        delta!.Contents.SetFurnace(Chunk2D.ToLocalCoord(tileX), Chunk2D.ToLocalCoord(tileY), in furnace);
        long key = FurnaceTiles.Key(tileX, tileY);
        if (furnace.IsEmpty)
        {
            _spill.Empty(key);
        }
        else
        {
            _spill.Stock(key);
        }

        if (FurnaceSmelter.CanProgress(in furnace, table))
        {
            _burning.Activate(key, in furnace);
        }

        _modified.Clear();
        InventorySlotRules.CollectModifiedSlots(before, bag.Slots, _modified);
        for (int i = 0; i < _modified.Count; i++)
        {
            _outbound.Pending.SlotChanges.Add(new OutboundSlotChange(connectionId, _modified[i].SlotIndex, _modified[i].Slot));
        }

        _markInventoryDirty(state);
        _changes.PublishTransfer(connectionId, tileX, tileY, in furnace);
        return OpStatus.Ok;
    }

    internal static OpStatus PutFrom(
        InventoryContainer bag,
        ref FurnaceState furnace,
        FurnaceSlot slot,
        ushort bagSlot,
        ushort quantity,
        ushort expectedItemId,
        ItemRules rules,
        SmeltingTable table)
    {
        if (bagSlot >= Math.Min(PlayerInventoryLayout.BagLimit, bag.Capacity))
        {
            return OpStatus.Invalid;
        }

        ItemSlot source = bag.GetSlot(bagSlot);
        if (source.IsEmpty || source.ItemId > ushort.MaxValue || (expectedItemId != 0 && source.ItemId != expectedItemId))
        {
            return OpStatus.Conflict;
        }

        ushort itemId = (ushort)source.ItemId;
        int offered = Math.Min(quantity == 0 ? source.Quantity : quantity, source.Quantity);
        int moved = FurnaceSlots.Put(ref furnace, slot, itemId, offered, rules.GetMaxStackSize(itemId), table);
        if (moved <= 0)
        {
            return OpStatus.Conflict;
        }

        int left = source.Quantity - moved;
        bag.SetSlot(bagSlot, left > 0 ? source with { Quantity = left } : ItemSlot.Empty);
        return OpStatus.Ok;
    }

    internal static OpStatus TakeInto(InventoryContainer bag, ref FurnaceState furnace, FurnaceSlot slot, ushort quantity, ushort expectedItemId, ItemRules rules)
    {
        (ushort itemId, ushort count) = FurnaceSlots.Held(in furnace, slot);
        if (count == 0 || (expectedItemId != 0 && itemId != expectedItemId))
        {
            return OpStatus.Conflict;
        }

        int wanted = quantity == 0 ? count : Math.Min(quantity, count);
        ItemSlot incoming = new(itemId, wanted);
        int remainder = PlayerInventoryLayout.TryAddBagItem(bag, in incoming, rules.GetMaxStackSize(itemId));
        int moved = wanted - remainder;
        if (moved <= 0)
        {
            return OpStatus.Conflict;
        }

        FurnaceSlots.Take(ref furnace, slot, moved);
        return OpStatus.Ok;
    }
}
