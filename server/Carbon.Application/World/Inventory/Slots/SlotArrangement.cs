// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Collections.Generic;
using System.Numerics;
using Carbon.Abstractions.World;
using Carbon.Application.World.Commands;
using Carbon.Application.World.Core;
using Carbon.Application.World.Players;
using Carbon.Contracts.Common;
using Carbon.Items.Catalog;
using Carbon.Items.Containers;

namespace Carbon.Application.World.Inventory.Slots;

/// <summary>Moving, splitting, sorting and destroying within a bag (ADR-020).</summary>
internal sealed class SlotArrangement(BagWorkRunner runner, WorldTables tables) : ISlotWork, IWorldCommandHandler
{
    /// <inheritdoc/>
    public ReadOnlySpan<WorldCommandKind> Kinds =>
    [
        WorldCommandKind.MoveInventorySlot, WorldCommandKind.SplitInventorySlot, WorldCommandKind.SortInventory,
        WorldCommandKind.DestroyInventoryItem,
    ];

    /// <inheritdoc/>
    public bool NeedsPosition => false;

    /// <inheritdoc/>
    public WorldMutationOutcome Run(in WorldCommand command) => runner.Run(this, in command);

    /// <inheritdoc/>
    public OpStatus ArrangeLocked(PlayerState state, Vector2 position, in WorldCommand command, List<(ushort SlotIndex, ItemSlot Slot)> changed)
    {
        ArgumentNullException.ThrowIfNull(state);
        ushort from = command.Arg0;
        if (command.Kind != WorldCommandKind.SortInventory && !InventorySlotRules.StillHolds(state.Inventory, from, command.Arg3))
        {
            return OpStatus.Conflict;
        }

        if (command.Kind == WorldCommandKind.MoveInventorySlot)
        {
            return InventorySlotRules.Move(tables.ItemRules, state.Inventory, from, command.Arg1, changed);
        }

        if (command.Kind == WorldCommandKind.SplitInventorySlot)
        {
            return InventorySlotRules.Split(
                tables.ItemRules, state.Inventory, from, command.Arg1, Math.Clamp(command.Arg2, 0, ushort.MaxValue), changed);
        }

        return command.Kind == WorldCommandKind.DestroyInventoryItem
            ? InventorySlotRules.Destroy(state.Inventory, from, command.Arg2, changed)
            : InventorySlotRules.Sort(tables.ItemRules, state.Inventory, changed);
    }
}
