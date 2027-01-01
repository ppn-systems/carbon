// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Threading.Tasks;
using Carbon.Abstractions.World;
using Carbon.Abstractions.World.Commerce;
using Carbon.Application.World.Commands;
using Carbon.Application.World.Core;
using Carbon.Application.World.Players.Economy;
using Carbon.Application.World.Replication;
using Carbon.Application.World.Replication.Messages.Inventory;
using Carbon.Contracts.Common;
using Carbon.Contracts.Items.Storage;

namespace Carbon.Application.World.Storage;

/// <summary>
/// The chest port of the world (ADR-072, ADR-123): a request to open a window, move a stack, quick stack or watch the
/// totals is queued and run on the tick (ADR-017).
/// </summary>
internal sealed class ChestService : IClosesWithWorld, IWorldStorageService
{
    private readonly WorldCommandQueue _commands = new();
    private readonly ChestWindows _windows;
    private readonly ChestHand _hand;
    private readonly ChestQuickStack _quickStack;
    private readonly StorageWatchers _watchers;
    private readonly BagLocks _bagLocks;
    private readonly OutboundTickBuffer _outbound;
    private readonly Func<WorldCommand, WorldMutationOutcome> _execute;

    /// <summary>Initializes a new instance of the <see cref="ChestService"/> class.</summary>
    /// <param name="windows">Who watches which chest.</param>
    /// <param name="hand">What moves stacks between bags and chests.</param>
    /// <param name="quickStack">What stacks a bag into the chests near.</param>
    /// <param name="watchers">Who watches the totals of the chests near.</param>
    /// <param name="bagLocks">Which bags are frozen: an open player-to-player trade or a guild war (ADR-059).</param>
    /// <param name="outbound">What the tick sends.</param>
    public ChestService(
        ChestWindows windows,
        ChestHand hand,
        ChestQuickStack quickStack,
        StorageWatchers watchers,
        BagLocks bagLocks,
        OutboundTickBuffer outbound)
    {
        _windows = windows ?? throw new ArgumentNullException(nameof(windows));
        _hand = hand ?? throw new ArgumentNullException(nameof(hand));
        _quickStack = quickStack ?? throw new ArgumentNullException(nameof(quickStack));
        _watchers = watchers ?? throw new ArgumentNullException(nameof(watchers));
        _bagLocks = bagLocks ?? throw new ArgumentNullException(nameof(bagLocks));
        _outbound = outbound ?? throw new ArgumentNullException(nameof(outbound));
        _execute = this.Execute;
    }

    /// <summary>Gets what is told each command that succeeded on this queue.</summary>
    public Action<WorldCommand>? Succeeded { get; init; }

    /// <inheritdoc/>
    public ValueTask<WorldMutationOutcome> SubmitChestOpenAsync(ulong connectionId, int tileX, int tileY, bool open) =>
        _commands.SubmitTargetedAsync(WorldCommandKind.ChestOpen, connectionId, Target(tileX, tileY), open ? (ushort)1 : (ushort)0, 0, 0);

    /// <inheritdoc/>
    public ValueTask<WorldMutationOutcome> SubmitChestTransferAsync(
        ulong connectionId,
        int tileX,
        int tileY,
        byte chestSlot,
        SlotTransfer transfer) =>
        _commands.SubmitTargetedAsync(
            WorldCommandKind.ChestTransfer,
            connectionId,
            Target(tileX, tileY),
            (ushort)(chestSlot | (transfer.Take ? 0x100 : 0)),
            transfer.BagSlot,
            transfer.Quantity | (transfer.ExpectedItemId << 16));

    /// <inheritdoc/>
    public ValueTask<WorldMutationOutcome> SubmitQuickStackAsync(ulong connectionId, ulong excludedSlots) =>
        _commands.SubmitTargetedAsync(WorldCommandKind.QuickStack, connectionId, excludedSlots, 0, 0, 0);

    /// <inheritdoc/>
    public ValueTask<WorldMutationOutcome> SubmitStorageWatchAsync(ulong connectionId, StorageWatchPurpose purpose) =>
        _commands.SubmitTargetedAsync(WorldCommandKind.StorageWatch, connectionId, 0, (ushort)purpose, 0, 0);

    /// <summary>Fails every queued request (world shutting down or player list being reset).</summary>
    public void FailPending() => _commands.FailAll(OpStatus.Conflict);

    /// <inheritdoc/>
    public void CloseLocked()
    {
    }

    /// <summary>Runs queued chest requests. Call on the tick, under the world lock.</summary>
    public void DrainLocked() => _commands.Drain(_execute);

    private WorldMutationOutcome Execute(WorldCommand command)
    {
        OpStatus status;
        if (command.Kind == WorldCommandKind.ChestOpen)
        {
            status = _windows.Open(command.ConnectionId, command.TileX, command.TileY, command.Arg0 != 0);
        }
        else if (command.Kind == WorldCommandKind.StorageWatch)
        {
            status = _watchers.WatchLocked(command.ConnectionId, (StorageWatchPurpose)command.Arg0);
        }
        else if (command.Kind == WorldCommandKind.QuickStack)
        {
            status = this.QuickStack(command);
        }
        else
        {
            // Only the four chest kinds are ever queued here; a bag frozen by a trade moves nothing (ADR-059).
            status = _bagLocks.IsBagLocked(command.ConnectionId)
                ? OpStatus.Forbidden
                : _hand.TransferLocked(
                    command.ConnectionId,
                    command.TileX,
                    command.TileY,
                    (byte)command.Arg0,
                    new SlotTransfer(
                        Take: (command.Arg0 & 0x100) != 0,
                        BagSlot: command.Arg1,
                        Quantity: (ushort)(command.Arg2 & 0xFFFF),
                        ExpectedItemId: (ushort)((uint)command.Arg2 >> 16)));
        }

        if (status == OpStatus.Ok)
        {
            this.Succeeded?.Invoke(command);
        }

        return new WorldMutationOutcome(status, 0);
    }

    private OpStatus QuickStack(WorldCommand command)
    {
        // The command's target carries the excluded slot mask as its two tile halves.
        ulong excluded = (uint)command.TileX | ((ulong)(uint)command.TileY << 32);
        if (_bagLocks.IsBagLocked(command.ConnectionId))
        {
            return OpStatus.Forbidden;
        }

        OpStatus status = _quickStack.RunLocked(command.ConnectionId, excluded, out int moved);
        if (status == OpStatus.Ok)
        {
            _outbound.Pending.QuickStacks.Add(new OutboundQuickStack(command.ConnectionId, moved));
        }

        return status;
    }

    // The command queue carries a target as TileX in the low and TileY in the high 32 bits.
    private static ulong Target(int tileX, int tileY) => (uint)tileX | ((ulong)(uint)tileY << 32);
}
