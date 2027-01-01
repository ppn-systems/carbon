// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Threading.Tasks;
using Carbon.Abstractions.World;
using Carbon.Abstractions.World.Commerce;
using Carbon.Application.World.Commands;
using Carbon.Application.World.Core;
using Carbon.Application.World.Players.Economy;
using Carbon.Contracts.Common;
using Carbon.Contracts.Items.Smelting;

namespace Carbon.Application.World.Smelting;

/// <summary>
/// The furnace port of the world (ADR-053): a request to open a window or move a stack is queued and run on the tick
/// (ADR-017).
/// </summary>
internal sealed class FurnaceService : IClosesWithWorld, IWorldSmeltingService
{
    private readonly WorldCommandQueue _commands = new();
    private readonly FurnaceHand _hand;
    private readonly FurnaceWatchers _watchers;
    private readonly BagLocks _bagLocks;
    private readonly Func<WorldCommand, WorldMutationOutcome> _execute;

    /// <summary>Initializes a new instance of the <see cref="FurnaceService"/> class.</summary>
    /// <param name="hand">What moves stacks between bags and furnaces.</param>
    /// <param name="watchers">Who watches which furnace.</param>
    /// <param name="bagLocks">Which bags are frozen: an open player-to-player trade or a guild war (ADR-059).</param>
    public FurnaceService(FurnaceHand hand, FurnaceWatchers watchers, BagLocks bagLocks)
    {
        _hand = hand ?? throw new ArgumentNullException(nameof(hand));
        _watchers = watchers ?? throw new ArgumentNullException(nameof(watchers));
        _bagLocks = bagLocks ?? throw new ArgumentNullException(nameof(bagLocks));
        _execute = this.Execute;
    }

    /// <summary>Gets what is told each command that succeeded on this queue.</summary>
    public Action<WorldCommand>? Succeeded { get; init; }

    /// <inheritdoc/>
    public ValueTask<WorldMutationOutcome> SubmitFurnaceOpenAsync(ulong connectionId, int tileX, int tileY, bool open) =>
        _commands.SubmitTargetedAsync(WorldCommandKind.FurnaceOpen, connectionId, Target(tileX, tileY), open ? (ushort)1 : (ushort)0, 0, 0);

    /// <inheritdoc/>
    public ValueTask<WorldMutationOutcome> SubmitFurnaceTransferAsync(
        ulong connectionId,
        int tileX,
        int tileY,
        FurnaceSlot slot,
        SlotTransfer transfer) =>
        _commands.SubmitTargetedAsync(
            WorldCommandKind.FurnaceTransfer,
            connectionId,
            Target(tileX, tileY),
            (ushort)((byte)slot | (transfer.Take ? 0x100 : 0)),
            transfer.BagSlot,
            transfer.Quantity | (transfer.ExpectedItemId << 16));

    /// <summary>Fails every queued request (world shutting down or the player list being reset).</summary>
    public void FailPending() => _commands.FailAll(OpStatus.Conflict);

    /// <inheritdoc/>
    public void CloseLocked()
    {
    }

    /// <summary>Runs the queued furnace requests. Call on the tick, under the world lock.</summary>
    public void DrainLocked() => _commands.Drain(_execute);

    private WorldMutationOutcome Execute(WorldCommand command)
    {
        // Only the two furnace kinds are ever queued here; a bag frozen by a player-to-player trade moves nothing (ADR-059).
        OpStatus status = command.Kind == WorldCommandKind.FurnaceOpen
            ? _watchers.Open(command.ConnectionId, command.TileX, command.TileY, command.Arg0 != 0)
            : _bagLocks.IsBagLocked(command.ConnectionId) ? OpStatus.Forbidden
            : _hand.TransferLocked(
                command.ConnectionId,
                command.TileX,
                command.TileY,
                (FurnaceSlot)(byte)command.Arg0,
                new SlotTransfer(
                    Take: (command.Arg0 & 0x100) != 0,
                    BagSlot: command.Arg1,
                    Quantity: (ushort)(command.Arg2 & 0xFFFF),
                    ExpectedItemId: (ushort)((uint)command.Arg2 >> 16)));
        if (status == OpStatus.Ok)
        {
            this.Succeeded?.Invoke(command);
        }

        return new WorldMutationOutcome(status, 0);
    }

    // The command queue carries a target as TileX in the low and TileY in the high 32 bits.
    private static ulong Target(int tileX, int tileY) => (uint)tileX | ((ulong)(uint)tileY << 32);
}
