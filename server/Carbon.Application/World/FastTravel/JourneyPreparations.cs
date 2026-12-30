// Copyright (c) 2026 PPN Systems. All rights reserved.

using System.Threading;
using Carbon.Application.World.Acts;
using Carbon.Application.World.Core.Combat;
using Carbon.Application.World.Players;
using Carbon.Application.World.Players.Activities;
using Carbon.Contracts.Maps.Travel;

namespace Carbon.Application.World.FastTravel;

/// <summary>
/// The one owner of preparing a journey by hand (ADR-187 D1): begins it and ends it. <see cref="JourneyWatch"/> steps the
/// ones that run.
/// </summary>
internal sealed class JourneyPreparations(
    Lock gate,
    PlayerRegistry players,
    TravelRules travel,
    StillnessCheck stillness,
    JourneyTimer timer,
    JourneyNews news,
    PreparingMarks marks)
{
    /// <summary>Begins the journey of the connection's player, or tells them why not; takes the world lock.</summary>
    /// <returns>False when the connection has no player here, who was then told nothing.</returns>
    public bool Begin(ulong connectionId, in JourneyPlan plan)
    {
        lock (gate)
        {
            if (!players.TryGetByConnection(connectionId, out PlayerState? state))
            {
                return false;
            }

            this.BeginLocked(state, in plan);
            return true;
        }
    }

    /// <summary>Begins the journey, or tells the player why not. Call under the world lock.</summary>
    public void BeginLocked(PlayerState state, in JourneyPlan plan)
    {
        ulong connectionId = state.Session.ConnectionId;
        if (state.Journey is { } running)
        {
            // A second reading of the scroll changes nothing: one journey is prepared at a time.
            if (running.Plan.Kind != JourneyKind.Recall || plan.Kind != JourneyKind.Recall)
            {
                news.Refused(connectionId, in plan, JourneyStop.Busy, 0U);
            }

            return;
        }

        JourneyStop barrier = travel.Barrier(state, plan.Kind, out uint waitMilliseconds);
        Quiet quiet = default;
        if (barrier == JourneyStop.None && !stillness.TryBegin(state, out quiet))
        {
            barrier = JourneyStop.Unavailable;
        }

        if (barrier != JourneyStop.None)
        {
            news.Refused(connectionId, in plan, barrier, waitMilliseconds);
            return;
        }

        state.Journey = new PreparingJourney(plan, timer.EndTick(plan.Kind), quiet);
        marks.Set(state.Entity, true);
        news.Begun(connectionId, in plan, timer.Milliseconds(plan.Kind));
    }

    /// <summary>Begins a recall by the scroll in the player's hand. Call under the world lock.</summary>
    public void BeginRecallLocked(PlayerState state)
    {
        JourneyPlan plan = new(JourneyKind.Recall, JourneyGoal.Home, 0UL, string.Empty, null);
        this.BeginLocked(state, in plan);
    }

    /// <summary>Breaks the running preparation and tells why. Nothing was paid. Call under the world lock.</summary>
    public void BreakLocked(PlayerState state, JourneyStop stop)
    {
        if (state.Journey is { } journey)
        {
            JourneyPlan plan = journey.Plan;
            news.Broken(state.Session.ConnectionId, in plan, stop);
            this.ClearLocked(state);
        }
    }

    /// <summary>Ends the preparation whose journey starts now. Call under the world lock.</summary>
    public void DepartLocked(PlayerState state)
    {
        if (state.Journey is { } journey)
        {
            JourneyPlan plan = journey.Plan;
            news.Departed(state.Session.ConnectionId, in plan);
            this.ClearLocked(state);
        }
    }

    private void ClearLocked(PlayerState state)
    {
        state.Journey = null;
        marks.Set(state.Entity, false);
    }
}
