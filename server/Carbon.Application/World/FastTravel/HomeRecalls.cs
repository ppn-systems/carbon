// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Collections.Generic;
using System.Threading;
using System.Threading.Tasks;
using Carbon.Abstractions.World;
using Carbon.Application.World.Hosting;
using Carbon.Application.World.Players;
using Carbon.Application.World.Replication;
using Carbon.Application.World.Replication.Messages;
using Carbon.Contracts.Common;
using Carbon.Contracts.Maps;
using Carbon.Items.Containers;
using Microsoft.Extensions.Logging;

namespace Carbon.Application.World.FastTravel;

/// <summary>
/// The home recalls by scroll: queued on the tick, started after the world lock, and the scroll given back when the
/// journey does not take place.
/// </summary>
internal sealed class HomeRecalls(
    Lock gate,
    TravelRules travel,
    Action<PendingRecall> returnScrollLocked,
    OutboundTickBuffer outbound,
    ILogger logger)
{
    private List<PendingRecall> _pending = [];
    private List<PendingRecall> _dispatching = [];
    private Func<ulong, Task<WorldTransferOutcome>>? _onRequested;

    public void SetCallback(Func<ulong, Task<WorldTransferOutcome>> callback) =>
        _onRequested = callback ?? throw new ArgumentNullException(nameof(callback));

    /// <summary>
    /// Queues a recall by the scroll in the player's hand, asking first what the journey will ask: a false answer leaves
    /// the scroll in the bag and tells why. Call under the world lock.
    /// </summary>
    public bool QueueLocked(PlayerState state)
    {
        // A lone world has no routes, so no destination.
        OpStatus status = _onRequested is null ? OpStatus.NotFound : travel.Check(state, WorldTransferPurpose.Recall);
        if (status != OpStatus.Ok)
        {
            this.TellRefusedLocked(state.Session.ConnectionId, status);
            return false;
        }

        ItemSlot scroll = state.Inventory.GetSlot(state.Session.SelectedHotbarSlot) with { Quantity = 1 };
        _pending.Add(new PendingRecall(state.Session.ConnectionId, state.SourceCharacter.Id, scroll));
        return true;
    }

    /// <summary>Hands the recalls queued this tick to the dispatch side. Call under the world lock.</summary>
    public void SwapLocked()
    {
        (_pending, _dispatching) = (_dispatching, _pending);
        _pending.Clear();
    }

    /// <summary>Starts the swapped recalls. Call after the world lock is released.</summary>
    public void Dispatch()
    {
        if (_dispatching.Count == 0)
        {
            return;
        }

        Func<ulong, Task<WorldTransferOutcome>>? handler = _onRequested;
        if (handler is null)
        {
            _dispatching.Clear();
            return;
        }

        for (int i = 0; i < _dispatching.Count; i++)
        {
            _ = this.TravelOrReturnScrollAsync(handler, _dispatching[i]);
        }

        _dispatching.Clear();
    }

    // The scroll pays for a journey, not for a try.
    private async Task TravelOrReturnScrollAsync(Func<ulong, Task<WorldTransferOutcome>> handler, PendingRecall recall)
    {
        OpStatus status = OpStatus.Conflict;
        try
        {
            WorldTransferOutcome outcome = await handler(recall.ConnectionId).ConfigureAwait(false);
            if (outcome.Status == OpStatus.Ok)
            {
                return;
            }

            status = outcome.Status;
        }
        catch (Exception ex) when (ex is not OutOfMemoryException)
        {
            logger.LogError(ex, "Post-tick home recall failed for connection {ConnectionId}.", recall.ConnectionId);
        }

        lock (gate)
        {
            returnScrollLocked(recall);
            this.TellRefusedLocked(recall.ConnectionId, status);
        }
    }

    // A recall is a journey, so the client words its refusal as a portal's.
    private void TellRefusedLocked(ulong connectionId, OpStatus status) =>
        outbound.Pending.ActionRefusals.Add(new OutboundActionRefusal(connectionId, MapOpCode.PortalInteract, status));
}
