// Copyright (c) 2026 PPN Systems. All rights reserved.

using Carbon.Contracts.Entities.Vitals;
using Carbon.Contracts.Entities.Vitals.S2C;
using Xunit;

namespace Carbon.Contracts.Tests;

/// <summary>Wire contract of how a player rests (ADR-206).</summary>
public sealed class RestPacketTests
{
    [Fact]
    public void RestChanged_RoundTrips()
    {
        using RestChangedEvent sent = new() { NetworkId = ulong.MaxValue - 1UL, Mode = RestMode.SleepingComfortable, BedTileX = -6_000, BedTileY = 1_200 };
        using RestChangedEvent copy = RestChangedEvent.Deserialize(sent.Serialize());

        Assert.Equal(sent.NetworkId, copy.NetworkId);
        Assert.Equal(RestMode.SleepingComfortable, copy.Mode);
        Assert.Equal(-6_000, copy.BedTileX);
        Assert.Equal(1_200, copy.BedTileY);
    }
}
