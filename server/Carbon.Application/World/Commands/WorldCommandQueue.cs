// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Collections.Concurrent;
using System.Threading;
using System.Threading.Tasks;
using Carbon.Abstractions.World;
using Carbon.Contracts.Common;
using Carbon.Contracts.Maps.Building;

namespace Carbon.Application.World.Commands;

/// <summary>
/// Lock-free queue of mutating requests submitted from network I/O threads and drained at the start of each fixed
/// tick (ADR-017 D1, D2, D4). Submitting never takes the world lock.
/// </summary>
internal sealed class WorldCommandQueue
{
    private readonly ConcurrentQueue<WorldCommand> _queue = new();
    private readonly WaitingRequests _waiting = new();
    private int _closed;
    private OpStatus _refusal;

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
        this.EnqueueAsync(new WorldCommand(kind, connectionId, tileX, tileY, structureType, rotation, 0, 0, 0, 0, null!));

    /// <summary>Queues a slot-based command (inventory, crafting); see <see cref="WorldCommandKind"/> for the arguments.</summary>
    public ValueTask<WorldMutationOutcome> SubmitAsync(WorldCommandKind kind, ulong connectionId, ushort arg0, ushort arg1 = 0, int arg2 = 0, ushort arg3 = 0) =>
        this.EnqueueAsync(new WorldCommand(kind, connectionId, 0, 0, StructureKind.None, StructureRotation.North, arg0, arg1, arg2, arg3, null!));

    /// <summary>
    /// Queues a slot-based command that writes what it did into <paramref name="report"/>, which the submitter reads once
    /// the task completed.
    /// </summary>
    public ValueTask<WorldMutationOutcome> SubmitReportedAsync(
        WorldCommandKind kind, ulong connectionId, ushort arg0, ushort arg1, int arg2, object report) =>
        this.EnqueueAsync(new WorldCommand(kind, connectionId, 0, 0, StructureKind.None, StructureRotation.North, arg0, arg1, arg2, 0, null!, report));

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
            0,
            null!));

    /// <summary>Queues a batch structure placement carrying tile coordinates in <paramref name="payload"/>.</summary>
    public ValueTask<WorldMutationOutcome> SubmitStructureBatchAsync(
        WorldCommandKind kind,
        ulong connectionId,
        StructureKind structureType,
        StructureRotation rotation,
        object payload) =>
        this.EnqueueAsync(new WorldCommand(kind, connectionId, 0, 0, structureType, rotation, 0, 0, 0, 0, null!, payload));

    /// <summary>Queues a tile command with a boolean flag stored in <c>Arg0</c>.</summary>
    public ValueTask<WorldMutationOutcome> SubmitTileFlagAsync(
        WorldCommandKind kind,
        ulong connectionId,
        int tileX,
        int tileY,
        bool flag) =>
        this.EnqueueAsync(new WorldCommand(kind, connectionId, tileX, tileY, StructureKind.None, StructureRotation.North, flag ? (ushort)1 : (ushort)0, 0, 0, 0, null!));

    /// <summary>Queues a command about one slot of a board or panel that stands on a tile.</summary>
    public ValueTask<WorldMutationOutcome> SubmitTileSlotAsync(WorldCommandKind kind, ulong connectionId, int tileX, int tileY, ushort slot, int arg2) =>
        this.EnqueueAsync(new WorldCommand(kind, connectionId, tileX, tileY, StructureKind.None, StructureRotation.North, slot, 0, arg2, 0, null!));

    /// <summary>Queues a command carrying an arbitrary payload and a boolean flag stored in <c>Arg0</c>.</summary>
    public ValueTask<WorldMutationOutcome> SubmitPayloadFlagAsync(
        WorldCommandKind kind,
        ulong connectionId,
        object payload,
        bool flag) =>
        this.EnqueueAsync(new WorldCommand(kind, connectionId, 0, 0, StructureKind.None, StructureRotation.North, flag ? (ushort)1 : (ushort)0, 0, 0, 0, null!, payload));

    /// <summary>Queues a command carrying a 64-bit target (split over TileX/TileY) and three arguments.</summary>
    public ValueTask<WorldMutationOutcome> SubmitTargetedAsync(WorldCommandKind kind, ulong connectionId, ulong target, ushort arg0, ushort arg1, int arg2) =>
        this.EnqueueAsync(new WorldCommand(kind, connectionId, (int)(uint)target, (int)(uint)(target >> 32), StructureKind.None, StructureRotation.North, arg0, arg1, arg2, 0, null!));

    /// <summary>Queues a command carrying a 64-bit target and a variable-length <paramref name="payload"/> (normal path, not the tick).</summary>
    public ValueTask<WorldMutationOutcome> SubmitTargetedAsync(WorldCommandKind kind, ulong connectionId, ulong target, object payload) =>
        this.EnqueueAsync(new WorldCommand(kind, connectionId, (int)(uint)target, (int)(uint)(target >> 32), StructureKind.None, StructureRotation.North, 0, 0, 0, 0, null!, payload));

    private ValueTask<WorldMutationOutcome> EnqueueAsync(WorldCommand command)
    {
        if (!_waiting.TryTake(command.ConnectionId))
        {
            return ValueTask.FromResult(new WorldMutationOutcome(OpStatus.RateLimited, 0));
        }

        TaskCompletionSource<WorldMutationOutcome> completion = new(TaskCreationOptions.RunContinuationsAsynchronously);
        _queue.Enqueue(command with { Completion = completion });

        // Read after the enqueue: a world that closed meanwhile may have emptied the queue before this command was in it.
        if (Volatile.Read(ref _closed) != 0)
        {
            this.RefuseQueued();
        }

        return new ValueTask<WorldMutationOutcome>(completion.Task);
    }

    /// <summary>
    /// Runs every queued command through <paramref name="execute"/> in arrival order and completes its task. Called by
    /// the tick while it holds the world lock; handler continuations run asynchronously, outside that lock.
    /// </summary>
    public void Drain(Func<WorldCommand, WorldMutationOutcome> execute)
    {
        ArgumentNullException.ThrowIfNull(execute);

        // Only drain what was queued when the tick started, so a flood of submissions cannot starve the tick.
        int budget = _queue.Count;
        for (int i = 0; i < budget && _queue.TryDequeue(out WorldCommand command); i++)
        {
            _waiting.Release(command.ConnectionId);
            try
            {
                _ = command.Completion.TrySetResult(execute(command));
            }
            catch (Exception ex) when (ex is not OutOfMemoryException)
            {
                // A failing command faults only its own handler; the tick and the other commands carry on.
                _ = command.Completion.TrySetException(ex);
            }
        }
    }

    /// <summary>
    /// Closes the queue (shutdown, ADR-017 D4): every queued command, and every one submitted later, is completed with
    /// <paramref name="status"/> without running.
    /// </summary>
    public void FailAll(OpStatus status)
    {
        _refusal = status;
        _ = Interlocked.Exchange(ref _closed, 1);
        this.RefuseQueued();
    }

    private void RefuseQueued()
    {
        while (_queue.TryDequeue(out WorldCommand command))
        {
            _waiting.Release(command.ConnectionId);
            _ = command.Completion.TrySetResult(new WorldMutationOutcome(_refusal, 0));
        }
    }
}
