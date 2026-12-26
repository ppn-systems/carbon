// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Collections.Generic;
using System.Numerics;
using Carbon.Abstractions.World;
using Carbon.Application.World.Commands;
using Carbon.Application.World.Hosting;
using Carbon.Application.World.Loot;
using Carbon.Application.World.Players;
using Carbon.Contracts.Common;
using Carbon.Economy.Loot;
using Carbon.Items.Catalog;
using Carbon.Items.Containers;

namespace Carbon.Application.World.Inventory;

/// <summary>Throwing a stack, or part of it, from the bag onto the ground.</summary>
internal sealed class ItemDrop(
    BagWorkRunner runner, WorldTables tables, IWorldClock clock, GroundLootService groundLoot, ushort tickRate, bool isArena)
    : ISlotWork, IWorldCommandHandler
{
    private readonly ushort _tickRate = tickRate == 0 ? (ushort)30 : tickRate;

    /// <inheritdoc/>
    public ReadOnlySpan<WorldCommandKind> Kinds => [WorldCommandKind.DropInventoryItem];

    /// <inheritdoc/>
    public bool NeedsPosition => true;

    // ADR-095: what is dropped in an arena would be swept away with it.
    /// <inheritdoc/>
    public WorldMutationOutcome Run(in WorldCommand command) =>
        isArena ? new WorldMutationOutcome(OpStatus.Forbidden, 0U) : runner.Run(this, in command);

    /// <inheritdoc/>
    public OpStatus ArrangeLocked(PlayerState state, Vector2 position, in WorldCommand command, List<(ushort SlotIndex, ItemSlot Slot)> changed)
    {
        ArgumentNullException.ThrowIfNull(state);
        return InventorySlotRules.StillHolds(state.Inventory, command.Arg0, command.Arg3)
            ? this.DropLocked(state, command.Arg0, command.Arg2, position, changed)
            : OpStatus.Conflict;
    }

    /// <summary>
    /// Drops all of a slot (or <paramref name="quantity"/> of it) as ground loot just beside the player; the player's own
    /// auto-collect ignores it until they walk away (they can still pick it up with the interact key).
    /// </summary>
    public OpStatus DropLocked(PlayerState state, ushort slotIndex, int quantity, Vector2 position, List<(ushort SlotIndex, ItemSlot Slot)> changed)
    {
        ArgumentNullException.ThrowIfNull(state);
        ArgumentNullException.ThrowIfNull(changed);
        if (slotIndex >= state.Inventory.Capacity)
        {
            return OpStatus.Invalid;
        }

        ItemSlot slot = state.Inventory.GetSlot(slotIndex);
        if (slot.IsEmpty)
        {
            return OpStatus.NotFound;
        }

        int dropQty = quantity <= 0 || quantity >= slot.Quantity ? slot.Quantity : quantity;
        ItemSlot dropStack = slot with { Quantity = dropQty };
        ItemSlot remainder = slot.Quantity > dropQty ? slot with { Quantity = slot.Quantity - dropQty } : ItemSlot.Empty;
        state.Inventory.SetSlot(slotIndex, in remainder);

        changed.Clear();
        changed.Add((slotIndex, remainder));
        // Same ground rules as kill loot (economy.json → groundLoot): reserved for the dropper, then anyone's, then gone.
        LootClaim claim = LootClaim.FromRules(
            tables.GroundLoot,
            state.Session.CharacterId,
            state.Session.PlayerNetworkId,
            clock.CurrentTick,
            _tickRate,
            clearOwnerWhenUnprotected: false);
        groundLoot.SpawnDropped(position, new Vector2(28f, 6f), in dropStack, in claim);
        return OpStatus.Ok;
    }
}
