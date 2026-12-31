// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Threading.Tasks;
using Carbon.Abstractions.World;
using Carbon.Abstractions.World.Building;
using Carbon.Application.World.Commands;

namespace Carbon.Application.World.Creative;

/// <summary>What a player asks of creative mode: items out of the palette and flight.</summary>
internal sealed class CreativeRequests(CreativeHand hand, CreativeFlight flight, WorldCommandQueue commands) : IWorldCreativeService, IWorldCommandHandler
{
    /// <inheritdoc/>
    public ReadOnlySpan<WorldCommandKind> Kinds => [WorldCommandKind.CreativeSpawnItem, WorldCommandKind.CreativeFlight];

    /// <inheritdoc/>
    public ValueTask<WorldMutationOutcome> SubmitCreativeAddAsync(ulong connectionId, ushort itemId, ushort quantity) =>
        this.SubmitAsync(connectionId, itemId, 0, quantity, CreativeInventoryOp.AddToBag);

    /// <inheritdoc/>
    public ValueTask<WorldMutationOutcome> SubmitCreativeSetSlotAsync(ulong connectionId, ushort itemId, ushort quantity, ushort targetSlot) =>
        this.SubmitAsync(connectionId, itemId, targetSlot, quantity, CreativeInventoryOp.SetSlot);

    /// <inheritdoc/>
    public ValueTask<WorldMutationOutcome> SubmitCreativeClearAsync(ulong connectionId) =>
        this.SubmitAsync(connectionId, 0, 0, 0, CreativeInventoryOp.ClearBackpack);

    private ValueTask<WorldMutationOutcome> SubmitAsync(ulong connectionId, ushort itemId, ushort targetSlot, ushort quantity, CreativeInventoryOp operation) =>
        commands.SubmitAsync(WorldCommandKind.CreativeSpawnItem, connectionId, itemId, targetSlot, quantity, (ushort)operation);

    /// <inheritdoc/>
    public ValueTask<WorldMutationOutcome> SubmitCreativeFlightAsync(ulong connectionId, bool isFlying) =>
        commands.SubmitAsync(WorldCommandKind.CreativeFlight, connectionId, isFlying ? (ushort)1 : (ushort)0);

    /// <inheritdoc/>
    public WorldMutationOutcome Run(in WorldCommand command) => command.Kind == WorldCommandKind.CreativeFlight
        ? new(flight.TrySet(command.ConnectionId, command.Arg0 != 0), 0)
        : new(hand.TryDo(command.ConnectionId, command.Arg0, (ushort)command.Arg2, command.Arg1, (CreativeInventoryOp)command.Arg3), 0);
}
