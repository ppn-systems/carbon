// Copyright (c) 2026 PPN Systems. All rights reserved.

using Carbon.Contracts.Maps.Travel;
using Carbon.Contracts.Maps.Travel.S2C;
using Xunit;

namespace Carbon.Contracts.Tests;

/// <summary>Wire contract of the news of a journey by hand (ADR-187 D6).</summary>
public sealed class JourneyStatusPacketTests
{
    [Fact]
    public void Status_RoundTrips()
    {
        using JourneyChangedEvent sent = new()
        {
            Phase = JourneyPhase.Refused,
            Kind = JourneyKind.Recall,
            Stop = JourneyStop.Weary,
            Goal = JourneyGoal.Waystone,
            GoalId = ulong.MaxValue - 3UL,
            Milliseconds = 179_500U,
        };
        using JourneyChangedEvent copy = JourneyChangedEvent.Deserialize(sent.Serialize());

        Assert.Equal(JourneyPhase.Refused, copy.Phase);
        Assert.Equal(JourneyKind.Recall, copy.Kind);
        Assert.Equal(JourneyStop.Weary, copy.Stop);
        Assert.Equal(JourneyGoal.Waystone, copy.Goal);
        Assert.Equal(ulong.MaxValue - 3UL, copy.GoalId);
        Assert.Equal(179_500U, copy.Milliseconds);
    }
}
