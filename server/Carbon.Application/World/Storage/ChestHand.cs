// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using Carbon.Application.World.Core;
using Carbon.Application.World.Players;
using Carbon.Application.World.Replication;
using Carbon.Contracts.Common;
using Carbon.Items.Catalog;
using Carbon.Items.Containers;
using Carbon.Items.Storage;
using Carbon.Maps.Building.Storage;

namespace Carbon.Application.World.Storage;

/// <summary>
/// The hand that moves a stack between a player's bag and a chest slot (ADR-072). What fits where is
/// <see cref="ChestSlotRules"/>'s rule; a refused transfer changes nothing. Call under the world lock.
/// </summary>
internal sealed class ChestHand(
    ChestAccess access,
    ChestWindows windows,
    ChestContents contents,
    WorldTables tables,
    BagReplicator replicator,
    Action<PlayerState> markInventoryDirty)
{
    private readonly ChestAccess _access = access ?? throw new ArgumentNullException(nameof(access));
    private readonly ChestWindows _windows = windows ?? throw new ArgumentNullException(nameof(windows));
    private readonly ChestContents _contents = contents ?? throw new ArgumentNullException(nameof(contents));
    private readonly WorldTables _tables = tables ?? throw new ArgumentNullException(nameof(tables));
    private readonly BagReplicator _replicator = replicator ?? throw new ArgumentNullException(nameof(replicator));
    private readonly Action<PlayerState> _markInventoryDirty = markInventoryDirty ?? throw new ArgumentNullException(nameof(markInventoryDirty));

    /// <summary>Moves items between the bag and a chest slot (synchronous form for the tick and tests).</summary>
    /// <param name="connectionId">Requesting player connection.</param>
    /// <param name="tileX">World tile X of the chest.</param>
    /// <param name="tileY">World tile Y of the chest.</param>
    /// <param name="chestSlot">The chest slot, or <see cref="byte.MaxValue"/> for wherever it fits.</param>
    /// <param name="take">Whether to take into the bag.</param>
    /// <param name="bagSlot">The bag slot.</param>
    /// <param name="quantity">Units to move; 0 moves the whole stack.</param>
    /// <param name="expectedItemId">Item id the client saw in the source slot.</param>
    /// <returns>The outcome.</returns>
    public OpStatus TransferLocked(
        ulong connectionId, int tileX, int tileY, byte chestSlot, bool take, ushort bagSlot, ushort quantity, ushort expectedItemId)
    {
        OpStatus status = _access.Resolve(connectionId, tileX, tileY, out PlayerState? state, out ChestHalves chest);
        if (status != OpStatus.Ok)
        {
            return status;
        }

        // So junk cannot block a crypt chest's refill.
        if (!take && !_access.TakesDeposits(tileX, tileY))
        {
            return OpStatus.Forbidden;
        }

        ChestState primary = chest.Primary?.Clone() ?? new ChestState();
        ChestState? secondary = chest.Pair.IsDouble ? (chest.Secondary?.Clone() ?? new ChestState()) : null;
        int capacity = chest.Pair.Capacity;
        ItemRules rules = _tables.ItemRules;
        InventoryContainer bag = state!.Inventory;
        ReadOnlySpan<ItemSlot> live = bag.Slots;
        Span<ItemSlot> before = stackalloc ItemSlot[live.Length];
        live.CopyTo(before);

        ChestRow row = new(primary, secondary, capacity);
        status = take
            ? ChestSlotRules.TakeInto(bag, in row, chestSlot, bagSlot, quantity, expectedItemId, rules)
            : ChestSlotRules.PutFrom(bag, in row, chestSlot, bagSlot, quantity, expectedItemId, rules);
        if (status != OpStatus.Ok)
        {
            return status;
        }

        _ = _replicator.Stage(state, before);

        _markInventoryDirty(state);
        _windows.Watch(connectionId, tileX, tileY);
        _contents.Store(in chest, primary, secondary);
        return OpStatus.Ok;
    }
}
