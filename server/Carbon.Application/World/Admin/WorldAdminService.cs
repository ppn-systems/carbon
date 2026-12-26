// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Collections.Concurrent;
using System.Threading;
using System.Threading.Tasks;
using Carbon.Abstractions.World.Admin;
using Carbon.Contracts.Common;

namespace Carbon.Application.World.Admin;

/// <summary>Admin commands (ADR-065): they queue off the lock and run on the tick.</summary>
internal sealed class WorldAdminService(string hostedWorldId, AdminActionTable acts, AdminLandmarkSearch landmarks)
{
    private readonly ConcurrentQueue<PendingAdminAction> _pendingAdminActions = new();

    /// <summary>Queues an admin command for the next tick; locating a point of interest runs off the lock.</summary>
    public ValueTask<WorldAdminOutcome> SubmitAdminActionAsync(
        WorldAdminRequest request,
        string? worldId = null,
        CancellationToken ct = default)
    {
        ArgumentNullException.ThrowIfNull(request);
        if (ct.IsCancellationRequested)
        {
            return ValueTask.FromCanceled<WorldAdminOutcome>(ct);
        }

        if (!string.IsNullOrWhiteSpace(worldId) && !string.Equals(worldId.Trim(), hostedWorldId, StringComparison.OrdinalIgnoreCase))
        {
            return ValueTask.FromResult(WorldAdminOutcome.Failed(OpStatus.NotFound, worldId));
        }

        if (request.Kind == WorldAdminActionKind.LocatePoi)
        {
            return ValueTask.FromResult(landmarks.Search(request));
        }

        PendingAdminAction pending = new(request);
        _pendingAdminActions.Enqueue(pending);
        return ct.CanBeCanceled
            ? new ValueTask<WorldAdminOutcome>(pending.Completion.Task.WaitAsync(ct))
            : new ValueTask<WorldAdminOutcome>(pending.Completion.Task);
    }

    /// <summary>Answers everything still queued when the world stops.</summary>
    public void FailPending()
    {
        while (_pendingAdminActions.TryDequeue(out PendingAdminAction? pending))
        {
            _ = pending.Completion.TrySetResult(WorldAdminOutcome.Failed(OpStatus.Conflict));
        }
    }

    /// <summary>Runs what was queued. Call under the world lock.</summary>
    public void DrainLocked()
    {
        if (_pendingAdminActions.IsEmpty)
        {
            return;
        }

        while (_pendingAdminActions.TryDequeue(out PendingAdminAction? pending))
        {
            WorldAdminOutcome outcome = acts.RunLocked(pending.Request);
            _ = pending.Completion.TrySetResult(outcome);
        }
    }

    private sealed class PendingAdminAction(WorldAdminRequest request)
    {
        public WorldAdminRequest Request { get; } = request;
        public TaskCompletionSource<WorldAdminOutcome> Completion { get; } = new(TaskCreationOptions.RunContinuationsAsynchronously);
    }
}
