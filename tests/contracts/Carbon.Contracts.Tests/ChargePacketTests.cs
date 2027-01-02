// Copyright (c) 2026 PPN Systems. All rights reserved.

using Carbon.Contracts.Entities.Attacks.S2C;
using Xunit;

namespace Carbon.Contracts.Tests;

/// <summary>Wire contract of a lit charge (ADR-228 D10, ADR-229 D4).</summary>
public sealed class ChargePacketTests
{
    [Fact]
    public void Lit_RoundTrips()
    {
        using ChargeLitEvent sent = new() { X = 1.5f, Y = -2f, ReachTiles = 2.5f, BlastTick = ulong.MaxValue - 1UL };
        using ChargeLitEvent copy = ChargeLitEvent.Deserialize(sent.Serialize());

        Assert.Equal(1.5f, copy.X);
        Assert.Equal(-2f, copy.Y);
        Assert.Equal(2.5f, copy.ReachTiles);
        Assert.Equal(ulong.MaxValue - 1UL, copy.BlastTick);
    }
}
