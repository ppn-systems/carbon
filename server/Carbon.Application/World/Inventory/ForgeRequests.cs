// Copyright (c) 2026 PPN Systems. All rights reserved.

using Carbon.Abstractions.World;
using Carbon.Application.World.Commands;
using Carbon.Application.World.Commerce;
using Carbon.Application.World.Enchanting;
using Carbon.Application.World.Sockets;
using Carbon.Contracts.Common;
using System;
using System.Threading.Tasks;

namespace Carbon.Application.World.Inventory;

/// <summary>What a player asks of the work on one item. Each request is queued for the tick, and rolls happen there.</summary>
internal sealed class ForgeRequests(
    ForgeEnhancementService forge, PlayerWalletService wallets, EnchantingService enchanting, SocketService sockets, WorldCommandQueue commands)
    : IWorldForgeService, IWorldCommandHandler
{
    /// <inheritdoc/>
    public ReadOnlySpan<WorldCommandKind> Kinds =>
        [WorldCommandKind.UpgradeInventoryItem, WorldCommandKind.RepairItem, WorldCommandKind.EnchantItem, WorldCommandKind.SocketItem];

    /// <inheritdoc/>
    public ValueTask<WorldMutationOutcome> SubmitUpgradeInventoryItemAsync(ulong connectionId, ushort slotIndex, ushort protectionItemId = 0) =>
        commands.SubmitAsync(WorldCommandKind.UpgradeInventoryItem, connectionId, slotIndex, protectionItemId);

    /// <inheritdoc/>
    public ValueTask<WorldMutationOutcome> SubmitRepairItemAsync(ulong connectionId, ushort slotIndex, ushort expectedItemId, byte steps, RepairVenue venue) =>
        commands.SubmitAsync(WorldCommandKind.RepairItem, connectionId, slotIndex, expectedItemId, steps, (ushort)venue);

    /// <inheritdoc/>
    public ValueTask<WorldMutationOutcome> SubmitEnchantItemAsync(ulong connectionId, ushort slotIndex, ushort expectedItemId, EnchantAction action, ushort scrollItemId, byte lineIndex) =>
        commands.SubmitAsync(WorldCommandKind.EnchantItem, connectionId, slotIndex, expectedItemId, (byte)action | (lineIndex << 8), scrollItemId);

    /// <inheritdoc/>
    public ValueTask<WorldMutationOutcome> SubmitSocketItemAsync(ulong connectionId, SocketAction action, ushort slotIndex, byte socketIndex, ushort gemSlotIndex) =>
        commands.SubmitAsync(WorldCommandKind.SocketItem, connectionId, slotIndex, gemSlotIndex, (byte)action | (socketIndex << 8));

    /// <inheritdoc/>
    public WorldMutationOutcome Run(in WorldCommand command) =>
        command.Kind == WorldCommandKind.UpgradeInventoryItem ? forge.TryEnhanceInventoryItem(command.ConnectionId, command.Arg0, command.Arg1)
        : command.Kind == WorldCommandKind.RepairItem ? wallets.TryRepairItem(command.ConnectionId, command.Arg0, command.Arg1, (byte)command.Arg2, (RepairVenue)command.Arg3)
        : command.Kind == WorldCommandKind.EnchantItem ? enchanting.TryEnchantItem(
            command.ConnectionId, command.Arg0, command.Arg1, (EnchantAction)(command.Arg2 & 0xFF), command.Arg3, (byte)((command.Arg2 >> 8) & 0xFF))
        : sockets.TrySocketItem(
            command.ConnectionId, (SocketAction)(command.Arg2 & 0xFF), command.Arg0, (byte)((command.Arg2 >> 8) & 0xFF), command.Arg1);
}
