// Copyright (c) 2026 PPN Systems. All rights reserved.

using System.Collections.Generic;
using Carbon.Application.World.Acts;
using Carbon.Application.World.Players;
using Carbon.Application.World.Players.Activities;
using Carbon.Contracts.Maps.Building;
using Carbon.Contracts.Maps.Travel;

namespace Carbon.Application.World.FastTravel;

/// <summary>
/// Steps the preparations on the tick (ADR-187 D2, D3): breaks the disturbed ones and starts the ones whose time has
/// come. A step with nobody preparing does nothing.
/// </summary>
internal sealed class JourneyWatch(
    PlayerRegistry players,
    JourneyPreparations preparations,
    StillnessCheck stillness,
    TravelRules travel,
    StationAccess stations,
    JourneyDepartures departures,
    JourneyTimer timer)
{
    /// <summary>
    /// Notes who attacks, casts or uses an item. Call before the step that takes the attack inputs, under the world lock.
    /// </summary>
    public void NoticeActsLocked()
    {
        foreach (KeyValuePair<ulong, PlayerState> pair in players)
        {
            PlayerState state = pair.Value;
            if (state.Journey is { } journey && state.HasPendingAttack &&
                !(journey.Plan.Kind == JourneyKind.Recall && this.ReadsScrollAgain(state)))
            {
                journey.Acted = true;
            }
        }
    }

    /// <summary>Breaks and starts. Call after everything that hurts in the tick, under the world lock.</summary>
    public void StepLocked()
    {
        foreach (KeyValuePair<ulong, PlayerState> pair in players)
        {
            PlayerState state = pair.Value;
            if (state.Journey is not { } journey)
            {
                continue;
            }

            JourneyStop stop = this.Disturbance(state, journey);
            bool due = stop == JourneyStop.None && timer.IsDue(journey.EndTick);
            if (due)
            {
                // Asked again at the end (D3): a fight or a wait may have come since it began.
                stop = travel.Barrier(state, journey.Plan.Kind, out _);
                if (stop == JourneyStop.None && !departures.TryLaunchLocked(state, journey.Plan))
                {
                    stop = JourneyStop.GoalGone;
                }
            }

            if (stop != JourneyStop.None)
            {
                preparations.BreakLocked(state, stop);
            }
            else if (due)
            {
                preparations.DepartLocked(state);
            }
        }
    }

    // Only the press that reads the scroll in the hand once more passes: a skill's code and another slot's number are both
    // something else than the selected slot.
    private bool ReadsScrollAgain(PlayerState state) =>
        state.PendingAttackAbility == state.Session.SelectedHotbarSlot && departures.HoldsScroll(state);

    // A blow in the last tick wins over the journey: the disturbance is asked before the time.
    private JourneyStop Disturbance(PlayerState state, PreparingJourney journey)
    {
        if (state.IsLingering)
        {
            return JourneyStop.Unavailable;
        }

        JourneyStop disturbed = stillness.Disturbance(state, ref journey.Quiet);
        if (disturbed != JourneyStop.None)
        {
            return disturbed;
        }

        if (journey.Acted || state.EatingSlot >= 0 || state.Build.Kind != BuildJobKind.None || state.Fishing.IsActive)
        {
            return JourneyStop.Acted;
        }

        return this.IsStationGone(state, journey.Plan) ? JourneyStop.GoalGone : JourneyStop.None;
    }

    private bool IsStationGone(PlayerState state, in JourneyPlan plan) =>
        plan.Station is { } tile &&
        !stations.IsNearLocked(
            state, tile.X, tile.Y, plan.Kind == JourneyKind.Balloon ? StructureKind.AirshipBalloon : StructureKind.Waystone);
}
