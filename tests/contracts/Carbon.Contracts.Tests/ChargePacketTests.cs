// Copyright (c) 2026 PPN Systems. All rights reserved.

using Carbon.Contracts.Entities.Attacks.S2C;
using Xunit;

namespace Carbon.Contracts.Tests;

/// <summary>Wire contract of a lit charge (ADR-228 D10).</summary>
public sealed class ChargePacketTests
{
    [Fact]
    public void Lit_RoundTrips()
    {
        using ChargeLitEvent sent = new() { FromX = -12.5f, FromY = 4_096f, X = 1.5f, Y = -2f, ReachTiles = 2.5f, BlastTick = ulong.MaxValue - 1UL };
        using ChargeLitEvent copy = ChargeLitEvent.Deserialize(sent.Serialize());

        Assert.Equal(-12.5f, copy.FromX);
        Assert.Equal(4_096f, copy.FromY);
        Assert.Equal(1.5f, copy.X);
        Assert.Equal(-2f, copy.Y);
        Assert.Equal(2.5f, copy.ReachTiles);
        Assert.Equal(ulong.MaxValue - 1UL, copy.BlastTick);
    }
}
