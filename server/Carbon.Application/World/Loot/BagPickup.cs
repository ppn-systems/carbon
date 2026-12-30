// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using Carbon.Application.World.Core;
using Carbon.Application.World.Core.Spatial;
using Carbon.Application.World.Players;
using Carbon.Application.World.Players.Ports;
using Carbon.Application.World.Replication;
using Carbon.Items.Containers;

namespace Carbon.Application.World.Loot;

/// <summary>
/// An item stack going from the ground into a bag: as much as fits, the changed slots replicated, and what follows a
/// changed bag. Called only under the world lock; allocation-free per tick.
/// </summary>
internal sealed class BagPickup
{
    private readonly WorldTables _tables;
    private readonly GroundLootBook _book;
    private readonly BagReplicator _replicator;
    private readonly ICharacterChanges _changes;
    private readonly Func<PlayerState, bool> _isBagLocked;
    private readonly Action<PlayerState, uint> _discovered;

    /// <summary>Initializes a new instance of the <see cref="BagPickup"/> class.</summary>
    /// <param name="tables">The tables as they are when read.</param>
    /// <param name="book">What lies on the ground.</param>
    /// <param name="replicator">Tells the changed slots.</param>
    /// <param name="changes">Told of the changed bag.</param>
    /// <param name="isBagLocked">Whether nothing may move into the bag now.</param>
    /// <param name="discovered">Told of the item picked up.</param>
    public BagPickup(
        WorldTables tables,
        GroundLootBook book,
        BagReplicator replicator,
        ICharacterChanges changes,
        Func<PlayerState, bool> isBagLocked,
        Action<PlayerState, uint> discovered)
    {
        _tables = tables ?? throw new ArgumentNullException(nameof(tables));
        _book = book ?? throw new ArgumentNullException(nameof(book));
        _replicator = replicator;
        _changes = changes ?? throw new ArgumentNullException(nameof(changes));
        _isBagLocked = isBagLocked ?? throw new ArgumentNullException(nameof(isBagLocked));
        _discovered = discovered ?? throw new ArgumentNullException(nameof(discovered));
    }

    /// <summary>Gets whether the player's bag takes nothing now; a locked bag picks up nothing, coins neither.</summary>
    public bool IsLocked(PlayerState state) => _isBagLocked(state);

    /// <summary>Moves as much of the stack as fits into the bag; <see langword="false"/> when none of it did.</summary>
    public bool TryTake(PlayerState state, in LocatedDrop located)
    {
        ArgumentNullException.ThrowIfNull(state);
        ItemSlot item = located.Drop.Item;
        int maxStack = _tables.ItemRules.GetMaxStackSize(item.ItemId);
        ReadOnlySpan<ItemSlot> before = state.Inventory.Slots;
        Span<ItemSlot> snapshot = stackalloc ItemSlot[before.Length];
        before.CopyTo(snapshot);

        int remainder = PlayerInventoryLayout.TryAddBagItem(state.Inventory, in item, maxStack);
        if (remainder >= item.Quantity)
        {
            return false;
        }

        _ = _replicator.Stage(state, snapshot);

        _changes.MarkDirty(state, inventoryChanged: true);
        if (located.Drop.IsFromProp)
        {
            // The chunk that no longer holds the prop is saved together with this bag, whoever felled it.
            _changes.MarkExchanged(state);
        }

        _discovered(state, item.ItemId);
        _book.Take(in located, remainder);
        return true;
    }
}
