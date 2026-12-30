// Copyright (c) 2026 PPN Systems. All rights reserved.

using Carbon.Application.World.Players.Activities;
using Carbon.Application.World.Replication;
using Carbon.Application.World.Replication.Messages.Player;
using Carbon.Contracts.Maps.Travel;

namespace Carbon.Application.World.FastTravel;

/// <summary>Stages what a traveller is told of their journey (ADR-187 D6). Call under the world lock.</summary>
internal sealed class JourneyNews(OutboundTickBuffer outbound)
{
    /// <summary>The preparation runs.</summary>
    public void Begun(ulong connectionId, in JourneyPlan plan, uint milliseconds) =>
        this.Tell(connectionId, JourneyPhase.Begun, in plan, JourneyStop.None, milliseconds);

    /// <summary>The time has passed and the journey starts.</summary>
    public void Departed(ulong connectionId, in JourneyPlan plan) =>
        this.Tell(connectionId, JourneyPhase.Departed, in plan, JourneyStop.None, 0U);

    /// <summary>The preparation was broken.</summary>
    public void Broken(ulong connectionId, in JourneyPlan plan, JourneyStop stop) =>
        this.Tell(connectionId, JourneyPhase.Broken, in plan, stop, 0U);

    /// <summary>It was never begun.</summary>
    public void Refused(ulong connectionId, in JourneyPlan plan, JourneyStop stop, uint waitMilliseconds) =>
        this.Tell(connectionId, JourneyPhase.Refused, in plan, stop, waitMilliseconds);

    private void Tell(ulong connectionId, JourneyPhase phase, in JourneyPlan plan, JourneyStop stop, uint milliseconds) =>
        outbound.Pending.JourneyStatuses.Add(
            new OutboundJourneyStatus(connectionId, phase, plan.Kind, stop, plan.Goal, plan.GoalId, milliseconds));
}
