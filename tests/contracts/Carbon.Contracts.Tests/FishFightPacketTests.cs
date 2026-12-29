// Copyright (c) 2026 PPN Systems. All rights reserved.

using Carbon.Contracts.Adventures.Fishing;
using Carbon.Contracts.Adventures.Fishing.C2S;
using Carbon.Contracts.Adventures.Fishing.S2C;
using Xunit;

namespace Carbon.Contracts.Tests;

/// <summary>Wire contract of the fishing contest (ADR-208).</summary>
public sealed class FishFightPacketTests
{
    [Fact]
    public void PlayFishFight_RoundTrips()
    {
        using PlayFishFight sent = new() { FirstStep = ushort.MaxValue - 1, Count = 64, Held = ulong.MaxValue - 2UL };
        using PlayFishFight copy = PlayFishFight.Deserialize(sent.Serialize());

        Assert.Equal(sent.FirstStep, copy.FirstStep);
        Assert.Equal(sent.Count, copy.Count);
        Assert.Equal(sent.Held, copy.Held);
    }

    [Theory]
    [InlineData(1, 1UL, true)]
    [InlineData(64, ulong.MaxValue, true)]
    [InlineData(6, 0x3FUL, true)]
    [InlineData(0, 0UL, false)]
    [InlineData(65, 0UL, false)]
    [InlineData(6, 0x40UL, false)]
    public void PlayFishFight_Validate_TakesOneTo64StepsAndNoBitBeyondThem(byte count, ulong held, bool valid)
    {
        using PlayFishFight packet = new() { Count = count, Held = held };

        Assert.Equal(valid, packet.Validate(out string? reason));
        Assert.Equal(valid, reason is null);
    }

    [Fact]
    public void FishFightStartedEvent_RoundTrips()
    {
        FishMoveWire[] moves = [new() { Target = 1, Steps = 2 }, new() { Target = ushort.MaxValue, Steps = 3 }];
        using FishFightStartedEvent sent = new()
        {
            ZoneSize = 1,
            MarkStart = 2,
            GaugeStart = 3,
            Fill = 4,
            Drain = 5,
            GraceSteps = 6,
            MaxSteps = 7,
            Rise = 8,
            Fall = 9,
            TopSpeed = 10,
            Bounce = 11,
            Moves = moves,
        };
        using FishFightStartedEvent copy = FishFightStartedEvent.Deserialize(sent.Serialize());

        Assert.Equal(1, copy.ZoneSize);
        Assert.Equal(2, copy.MarkStart);
        Assert.Equal(3, copy.GaugeStart);
        Assert.Equal(4, copy.Fill);
        Assert.Equal(5, copy.Drain);
        Assert.Equal(6, copy.GraceSteps);
        Assert.Equal(7, copy.MaxSteps);
        Assert.Equal(8, copy.Rise);
        Assert.Equal(9, copy.Fall);
        Assert.Equal(10, copy.TopSpeed);
        Assert.Equal(11, copy.Bounce);
        Assert.Equal(moves, copy.Moves.ToArray());
    }
}
