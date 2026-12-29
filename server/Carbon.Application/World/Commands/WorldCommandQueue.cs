// Copyright (c) 2026 PPN Systems. All rights reserved.

using Carbon.Application.World.Hosting;
using System;
using System.Threading.Tasks;
using Carbon.Abstractions.World;
using Carbon.Contracts.Common;
using Carbon.Contracts.Maps.Building;

namespace Carbon.Application.World.Commands;

/// <summary>
/// The mutating commands submitted from network I/O threads and drained at the start of each fixed tick (ADR-017 D1, D2,
/// D4): an <see cref="AnsweredQueue{TRequest, TAnswer}"/> of <see cref="WorldCommand"/>, limited per connection.
/// </summary>
internal sealed class WorldCommandQueue : IClosesWithWorld
{
    private readonly AnsweredQueue<WorldCommand, WorldMutationOutcome> _queue = new(new ConnectionWaitingLimit<WorldCommand, WorldMutationOutcome>(
        static command => command.ConnectionId, new WorldMutationOutcome(OpStatus.RateLimited, 0)));

    /// <summary>Gets the number of queued commands.</summary>
    internal int Count => _queue.Count;

    /// <summary>
    /// Queues a command and returns a task that completes once a tick has processed it, or immediately with
    /// <see cref="OpStatus.RateLimited"/> when the connection already has <see cref="WaitingRequests.Limit"/> queued.
    /// </summary>
    public ValueTask<WorldMutationOutcome> SubmitAsync(
        WorldCommandKind kind,
        ulong connectionId,
        int tileX,
        int tileY,
        StructureKind structureType = StructureKind.None,
        StructureRotation rotation = StructureRotation.North) =>
        this.EnqueueAsync(new WorldCommand(kind, connectionId, tileX, tileY, structureType, rotation, 0, 0, 0, 0));

    /// <summary>Queues a slot-based command (inventory, crafting); see <see cref="WorldCommandKind"/> for the arguments.</summary>
    public ValueTask<WorldMutationOutcome> SubmitAsync(WorldCommandKind kind, ulong connectionId, ushort arg0, ushort arg1 = 0, int arg2 = 0, ushort arg3 = 0) =>
        this.EnqueueAsync(new WorldCommand(kind, connectionId, 0, 0, StructureKind.None, StructureRotation.North, arg0, arg1, arg2, arg3));

    /// <summary>
    /// Queues a slot-based command that writes what it did into <paramref name="report"/>, which the submitter reads once
    /// the task completed.
    /// </summary>
    public ValueTask<WorldMutationOutcome> SubmitReportedAsync(
        WorldCommandKind kind, ulong connectionId, ushort arg0, ushort arg1, int arg2, object report) =>
        this.EnqueueAsync(new WorldCommand(kind, connectionId, 0, 0, StructureKind.None, StructureRotation.North, arg0, arg1, arg2, 0, report));

    /// <summary>Queues a command targeting a 64-bit entity network ID with two 16-bit arguments.</summary>
    public ValueTask<WorldMutationOutcome> SubmitEntityCommandAsync(WorldCommandKind kind, ulong connectionId, ulong targetNetworkId, ushort arg0, ushort arg1 = 0) =>
        this.EnqueueAsync(new WorldCommand(
            kind,
            connectionId,
            unchecked((int)(uint)targetNetworkId),
            unchecked((int)(uint)(targetNetworkId >> 32)),
            StructureKind.None,
            StructureRotation.North,
            arg0,
            arg1,
            0,
            0));

    /// <summary>Queues a batch structure placement carrying tile coordinates in <paramref name="payload"/>.</summary>
    public ValueTask<WorldMutationOutcome> SubmitStructureBatchAsync(
        WorldCommandKind kind,
        ulong connectionId,
        StructureKind structureType,
        StructureRotation rotation,
        object payload) =>
        this.EnqueueAsync(new WorldCommand(kind, connectionId, 0, 0, structureType, rotation, 0, 0, 0, 0, payload));

    /// <summary>Queues a tile command with a boolean flag stored in <c>Arg0</c>.</summary>
    public ValueTask<WorldMutationOutcome> SubmitTileFlagAsync(
        WorldCommandKind kind,
        ulong connectionId,
        int tileX,
        int tileY,
        bool flag) =>
        this.EnqueueAsync(new WorldCommand(kind, connectionId, tileX, tileY, StructureKind.None, StructureRotation.North, flag ? (ushort)1 : (ushort)0, 0, 0, 0));

    /// <summary>Queues a command about one slot of a board or panel that stands on a tile.</summary>
    public ValueTask<WorldMutationOutcome> SubmitTileSlotAsync(WorldCommandKind kind, ulong connectionId, int tileX, int tileY, ushort slot, int arg2) =>
        this.EnqueueAsync(new WorldCommand(kind, connectionId, tileX, tileY, StructureKind.None, StructureRotation.North, slot, 0, arg2, 0));

    /// <summary>Queues a command carrying an arbitrary payload and a boolean flag stored in <c>Arg0</c>.</summary>
    public ValueTask<WorldMutationOutcome> SubmitPayloadFlagAsync(
        WorldCommandKind kind,
        ulong connectionId,
        object payload,
        bool flag) =>
        this.EnqueueAsync(new WorldCommand(kind, connectionId, 0, 0, StructureKind.None, StructureRotation.North, flag ? (ushort)1 : (ushort)0, 0, 0, 0, payload));

    /// <summary>Queues a command carrying a 64-bit target (split over TileX/TileY) and three arguments.</summary>
    public ValueTask<WorldMutationOutcome> SubmitTargetedAsync(WorldCommandKind kind, ulong connectionId, ulong target, ushort arg0, ushort arg1, int arg2) =>
        this.EnqueueAsync(new WorldCommand(kind, connectionId, (int)(uint)target, (int)(uint)(target >> 32), StructureKind.None, StructureRotation.North, arg0, arg1, arg2, 0));

    /// <summary>Queues a command carrying a 64-bit target and a variable-length <paramref name="payload"/> (normal path, not the tick).</summary>
    public ValueTask<WorldMutationOutcome> SubmitTargetedAsync(WorldCommandKind kind, ulong connectionId, ulong target, object payload) =>
        this.EnqueueAsync(new WorldCommand(kind, connectionId, (int)(uint)target, (int)(uint)(target >> 32), StructureKind.None, StructureRotation.North, 0, 0, 0, 0, payload));

    private ValueTask<WorldMutationOutcome> EnqueueAsync(WorldCommand command) => _queue.SubmitAsync(command);

    /// <summary>
    /// Runs every queued command through <paramref name="execute"/> in arrival order and completes its task. Called by
    /// the tick while it holds the world lock.
    /// </summary>
    public void Drain(Func<WorldCommand, WorldMutationOutcome> execute) => _queue.Drain(execute);

    /// <summary>
    /// Closes the queue (shutdown, ADR-017 D4): every queued command, and every one submitted later, is completed with
    /// <paramref name="status"/> without running.
    /// </summary>
    public void FailAll(OpStatus status) => _queue.Close(new WorldMutationOutcome(status, 0));

    /// <inheritdoc/>
    public void FailPending() => this.FailAll(OpStatus.Conflict);

    /// <inheritdoc/>
    public void CloseLocked()
    {
    }
}
