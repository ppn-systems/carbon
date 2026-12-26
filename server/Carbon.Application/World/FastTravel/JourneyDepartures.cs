// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Collections.Generic;
using System.Threading;
using System.Threading.Tasks;
using Carbon.Abstractions.World;
using Carbon.Application.World.Players;
using Carbon.Contracts.Common;
using Carbon.Contracts.Maps;
using Carbon.Items.Containers;
using Microsoft.Extensions.Logging;

namespace Carbon.Application.World.FastTravel;

/// <summary>A prepared journey about to start, with the scroll that paid for it.</summary>
internal readonly record struct Departure(ulong ConnectionId, Guid CharacterId, JourneyPlan Plan, ItemSlot? Scroll);

/// <summary>
/// The journeys whose preparation ended: queued on the tick, started after the world lock, and the scroll given back when
/// one does not take place.
/// </summary>
internal sealed class JourneyDepartures(
    Lock gate,
    ScrollFare fare,
    Action<Departure> returnScrollLocked,
    JourneyNews news,
    ILogger logger)
{
    private List<Departure> _pending = [];
    private List<Departure> _dispatching = [];
    private Func<Departure, Task<WorldTransferOutcome>>? _onDeparture;

    /// <summary>Sets who makes the journeys; a lone world has nobody.</summary>
    public void SetCallback(Func<Departure, Task<WorldTransferOutcome>> callback) =>
        _onDeparture = callback ?? throw new ArgumentNullException(nameof(callback));

    /// <inheritdoc cref="ScrollFare.HoldsScroll"/>
    public bool HoldsScroll(PlayerState state) => fare.HoldsScroll(state);

    /// <summary>Takes the fare and queues the journey; false when there is nothing to pay with. Under the world lock.</summary>
    public bool TryLaunchLocked(PlayerState state, in JourneyPlan plan)
    {
        ItemSlot? paid = null;
        if (_onDeparture is null)
        {
            return false;
        }

        if (plan.Kind == JourneyKind.Recall)
        {
            if (!fare.TryTake(state, out ItemSlot scroll))
            {
                return false;
            }

            paid = scroll;
        }

        _pending.Add(new Departure(state.Session.ConnectionId, state.SourceCharacter.Id, plan, paid));
        return true;
    }

    /// <summary>Hands the journeys queued this tick to the dispatch side. Call under the world lock.</summary>
    public void SwapLocked()
    {
        (_pending, _dispatching) = (_dispatching, _pending);
        _pending.Clear();
    }

    /// <summary>Starts the swapped journeys. Call after the world lock is released.</summary>
    public void Dispatch()
    {
        if (_dispatching.Count == 0 || _onDeparture is not { } handler)
        {
            return;
        }

        for (int i = 0; i < _dispatching.Count; i++)
        {
            _ = this.TravelOrReturnAsync(handler, _dispatching[i]);
        }

        _dispatching.Clear();
    }

    // The scroll pays for a journey, not for a try.
    private async Task TravelOrReturnAsync(Func<Departure, Task<WorldTransferOutcome>> handler, Departure departure)
    {
        OpStatus status = OpStatus.Conflict;
        try
        {
            WorldTransferOutcome outcome = await handler(departure).ConfigureAwait(false);
            if (outcome.Status == OpStatus.Ok)
            {
                return;
            }

            status = outcome.Status;
        }
        catch (Exception ex) when (ex is not OutOfMemoryException)
        {
            logger.LogError(ex, "A prepared journey failed for connection {ConnectionId}.", departure.ConnectionId);
        }

        lock (gate)
        {
            if (departure.Scroll is not null)
            {
                returnScrollLocked(departure);
            }

            JourneyPlan plan = departure.Plan;
            news.Broken(
                departure.ConnectionId,
                in plan,
                status is OpStatus.NotFound or OpStatus.OutOfRange ? JourneyStop.GoalGone : JourneyStop.Unavailable);
        }
    }
}
