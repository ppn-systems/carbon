// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Threading;
using System.Threading.Tasks;
using Carbon.Abstractions.World.Admin;
using Carbon.Application.World.Admin.Navigation;
using Carbon.Application.World.Commands;
using Carbon.Application.World.Core;
using Carbon.Contracts.Common;

namespace Carbon.Application.World.Admin;

/// <summary>Admin commands (ADR-065): they queue off the lock and run on the tick.</summary>
internal sealed class WorldAdminService(string hostedWorldId, AdminActionTable acts, AdminLandmarkSearch landmarks) : IClosesWithWorld
{
    private readonly AnsweredQueue<WorldAdminRequest, WorldAdminOutcome> _actions = new();
    private readonly Func<WorldAdminRequest, WorldAdminOutcome> _run = acts.RunLocked;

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

        ValueTask<WorldAdminOutcome> answer = _actions.SubmitAsync(request);
        return ct.CanBeCanceled ? new ValueTask<WorldAdminOutcome>(answer.AsTask().WaitAsync(ct)) : answer;
    }

    /// <summary>Answers every command, waiting or later, when the world stops.</summary>
    public void FailPending() => _actions.Close(WorldAdminOutcome.Failed(OpStatus.Conflict));

    /// <inheritdoc/>
    public void CloseLocked()
    {
    }

    /// <summary>Runs what was queued when it was called. Call under the world lock.</summary>
    public void DrainLocked() => _actions.Drain(_run);
}
