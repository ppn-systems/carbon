// Copyright (c) 2026 PPN Systems. All rights reserved.

using Carbon.Items.Catalog;
using System;
using System.Collections.Generic;
using Carbon.Application.World.Hosting;
using Carbon.Application.World.Loot;
using Carbon.Application.World.Players;
using Carbon.Application.World.Replication;
using Carbon.Application.World.Replication.Messages;
using Carbon.Application.World.Storage;
using Carbon.Items.Containers;
using Carbon.Maps.Building.Construction;
using Carbon.Simulation.World;

namespace Carbon.Application.World.Construction;

/// <summary>
/// <see cref="IMaterialSource"/> over one player's inventory. Rebound per call so ticks do not allocate; slot changes
/// are queued for the owning client and refunds that do not fit drop as ground loot. What the bag is short of comes
/// from the plain stacks of the chests in reach of the builder and the site (ADR-123).
/// </summary>
internal sealed class PlayerMaterialSource : IMaterialSource
{
    private readonly ConstructionService _construction;
    private readonly WorldSimulation _simulation;
    private readonly GroundLootService _groundLoot;
    private readonly OutboundTickBuffer _outbound;
    private readonly ICharacterChanges _changes;
    private readonly IBagLocks _bags;
    private readonly ChestService _storage;
    private readonly List<ReachedChest> _reach = new(32);
    private PlayerState? _state;
    private (int X, int Y)? _site;

    /// <summary>Initializes a new instance of the <see cref="PlayerMaterialSource"/> class.</summary>
    public PlayerMaterialSource(
        ConstructionService construction,
        WorldSimulation simulation,
        GroundLootService groundLoot,
        OutboundTickBuffer outbound,
        ICharacterChanges changes,
        ChestService storage,
        IBagLocks bags)
    {
        _construction = construction;
        _simulation = simulation;
        _groundLoot = groundLoot;
        _outbound = outbound;
        _changes = changes;
        _storage = storage;
        _bags = bags;
    }

    /// <summary>
    /// Points the source at the player whose bag pays next, at <paramref name="site"/> when materials are taken for work
    /// there. Without a site only the bag is used.
    /// </summary>
    public void Bind(PlayerState state, (int X, int Y)? site = null)
    {
        _state = state;
        _site = site;
    }

    /// <inheritdoc/>
    public int CountOf(string itemId)
    {
        if (_state is null || !_construction.TryResolveItemId(itemId, out uint id, out _))
        {
            return 0;
        }

        int inBag = _state.Inventory.CountItem(id);
        if (_site is not (int x, int y))
        {
            return inBag;
        }

        ChestReach reach = _storage.Nearby.FindLocked(_state, x, y, _reach);
        return (int)Math.Min(int.MaxValue, (long)inBag + _storage.Nearby.CountLocked(in reach, id));
    }

    /// <inheritdoc/>
    public int Take(string itemId, int quantity)
    {
        if (_state is null || !_construction.TryResolveItemId(itemId, out uint id, out _) || _bags.IsBagLocked(_state.Session.ConnectionId))
        {
            return 0;
        }

        int removed = 0;
        int fromBag = Math.Min(quantity, _state.Inventory.CountItem(id));
        if (fromBag > 0)
        {
            InventoryContainer inventory = _state.Inventory;
            Span<ItemSlot> before = stackalloc ItemSlot[inventory.Slots.Length];
            inventory.Slots.CopyTo(before);
            removed = inventory.TryRemove(id, fromBag);
            this.QueueSlotChanges(before);
        }

        if (removed < quantity && _site is (int x, int y))
        {
            ChestReach reach = _storage.Nearby.FindLocked(_state, x, y, _reach);
            removed += _storage.Nearby.TakeLocked(in reach, id, quantity - removed);
        }

        return removed;
    }

    /// <inheritdoc/>
    public void Add(string itemId, int quantity)
    {
        if (quantity > 0 && _construction.TryResolveItemId(itemId, out uint id, out int maxStack))
        {
            this.TryGiveItem(id, quantity, maxStack);
        }
    }

    private void TryGiveItem(uint id, int quantity, int maxStack)
    {
        if (_state is null || quantity <= 0)
        {
            return;
        }

        InventoryContainer inventory = _state.Inventory;
        Span<ItemSlot> before = stackalloc ItemSlot[inventory.Slots.Length];
        inventory.Slots.CopyTo(before);
        ItemSlot item = new(id, quantity);
        int remainder = PlayerInventoryLayout.TryAddBagItem(inventory, in item, maxStack);
        this.QueueSlotChanges(before);
        if (remainder > 0 && _simulation.Entities.HasTransform(_state.Entity))
        {
            ItemSlot overflow = new(id, remainder);
            _groundLoot.Spawn(_simulation.Entities.GetTransform(_state.Entity).Position, in overflow);
        }
    }

    private void QueueSlotChanges(ReadOnlySpan<ItemSlot> before)
    {
        PlayerState state = _state!;
        ReadOnlySpan<ItemSlot> after = state.Inventory.Slots;
        bool changed = false;
        for (int i = 0; i < after.Length; i++)
        {
            if (before[i] != after[i])
            {
                _outbound.Pending.SlotChanges.Add(new OutboundSlotChange(state.Session.ConnectionId, (ushort)i, after[i]));
                changed = true;
            }
        }

        if (changed)
        {
            _changes.MarkDirty(state, inventoryChanged: true);
            _changes.MarkExchanged(state);
        }
    }
}
