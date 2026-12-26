// Copyright (c) 2026 PPN Systems. All rights reserved.

using Carbon.Abstractions.World;
using Carbon.Application.World.Commands;
using Carbon.Contracts.Common;
using Carbon.Items.Containers;
using System;
using System.Collections.Generic;
using System.Threading.Tasks;

namespace Carbon.Application.World.Inventory;

/// <summary>What a player asks of their own bag: queued for the tick and run on it.</summary>
internal sealed class InventoryRequests(InventoryCommandService bag, WorldCommandQueue commands) : IWorldInventoryService, IWorldCommandHandler
{
    /// <inheritdoc/>
    public ReadOnlySpan<WorldCommandKind> Kinds =>
    [
        WorldCommandKind.SelectHotbarSlot, WorldCommandKind.CraftRecipe, WorldCommandKind.MoveInventorySlot,
        WorldCommandKind.SplitInventorySlot, WorldCommandKind.SortInventory, WorldCommandKind.DestroyInventoryItem,
        WorldCommandKind.DropInventoryItem,
    ];

    /// <inheritdoc/>
    public bool TryGetInventorySnapshot(ulong connectionId, List<(ushort SlotIndex, ItemSlot Slot)> output) =>
        bag.TryGetInventorySnapshot(connectionId, output);

    /// <inheritdoc/>
    public OpStatus EnqueuePickupLoot(ulong connectionId, ulong lootNetworkId) => bag.EnqueuePickupLoot(connectionId, lootNetworkId);

    /// <inheritdoc/>
    public ValueTask<WorldMutationOutcome> SubmitSelectHotbarSlotAsync(ulong connectionId, byte slotIndex) =>
        commands.SubmitAsync(WorldCommandKind.SelectHotbarSlot, connectionId, slotIndex);

    /// <inheritdoc/>
    public ValueTask<WorldMutationOutcome> SubmitCraftRecipeAsync(ulong connectionId, ushort recipeId, ushort quantity) =>
        commands.SubmitAsync(WorldCommandKind.CraftRecipe, connectionId, recipeId, quantity);

    /// <inheritdoc/>
    public ValueTask<WorldMutationOutcome> SubmitMoveInventorySlotAsync(ulong connectionId, ushort fromSlot, ushort toSlot, ushort expectedItemId) =>
        commands.SubmitAsync(WorldCommandKind.MoveInventorySlot, connectionId, fromSlot, toSlot, arg3: expectedItemId);

    /// <inheritdoc/>
    public ValueTask<WorldMutationOutcome> SubmitSplitInventorySlotAsync(ulong connectionId, ushort fromSlot, ushort toSlot, ushort quantity, ushort expectedItemId) =>
        commands.SubmitAsync(WorldCommandKind.SplitInventorySlot, connectionId, fromSlot, toSlot, quantity, expectedItemId);

    /// <inheritdoc/>
    public ValueTask<WorldMutationOutcome> SubmitSortInventoryAsync(ulong connectionId) =>
        commands.SubmitAsync(WorldCommandKind.SortInventory, connectionId, arg0: 0);

    /// <inheritdoc/>
    public ValueTask<WorldMutationOutcome> SubmitDestroyInventoryItemAsync(ulong connectionId, ushort slotIndex, int quantity, ushort expectedItemId) =>
        commands.SubmitAsync(WorldCommandKind.DestroyInventoryItem, connectionId, slotIndex, arg2: quantity, arg3: expectedItemId);

    /// <inheritdoc/>
    public ValueTask<WorldMutationOutcome> SubmitDropInventoryItemAsync(ulong connectionId, ushort slotIndex, int quantity, ushort expectedItemId) =>
        commands.SubmitAsync(WorldCommandKind.DropInventoryItem, connectionId, slotIndex, arg2: quantity, arg3: expectedItemId);

    /// <inheritdoc/>
    public WorldMutationOutcome Run(in WorldCommand command) =>
        command.Kind == WorldCommandKind.SelectHotbarSlot ? new(bag.TrySelectHotbarSlot(command.ConnectionId, (byte)command.Arg0), 0)
        : command.Kind == WorldCommandKind.CraftRecipe ? new(bag.TryCraftRecipe(command.ConnectionId, command.Arg0, command.Arg1), 0)
        : command.Kind == WorldCommandKind.MoveInventorySlot ? new(bag.TryMoveInventorySlot(command.ConnectionId, command.Arg0, command.Arg1, command.Arg3), 0)
        : command.Kind == WorldCommandKind.SplitInventorySlot ? new(
            bag.TrySplitInventorySlot(command.ConnectionId, command.Arg0, command.Arg1, (ushort)Math.Clamp(command.Arg2, 0, ushort.MaxValue), command.Arg3),
            0)
        : command.Kind == WorldCommandKind.SortInventory ? new(bag.TrySortInventory(command.ConnectionId), 0)
        : command.Kind == WorldCommandKind.DestroyInventoryItem ? new(bag.TryDestroyInventoryItem(command.ConnectionId, command.Arg0, command.Arg2, command.Arg3), 0)
        : new(bag.TryDropInventoryItem(command.ConnectionId, command.Arg0, command.Arg2, command.Arg3), 0);
}
