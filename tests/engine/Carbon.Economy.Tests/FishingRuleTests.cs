// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Numerics;
using Carbon.Economy.Fishing;
using Carbon.Primitives.Random;
using FluentAssertions;
using Xunit;

namespace Carbon.Economy.Tests;

/// <summary>What the numbers of <c>fishing.json</c> mean: reach, the wait for a bite and the window to reel.</summary>
public sealed class FishingRuleTests
{
    private const ushort TickRate = 30;

    /// <summary>The shipped window of 1.5 seconds.</summary>
    private const ulong Window = 45UL;

    [Theory]
    [InlineData(192f, true)]
    [InlineData(192.1f, false)]
    public void IsInReach_AtTheCastRange_IncludesTheRim(float distance, bool reached) =>
        ShippedConfig.Fishing.IsInReach(new Vector2(10f, 10f), new Vector2(10f + distance, 10f), 32f).Should().Be(reached);

    [Fact]
    public void RollWaitTicks_InTheRain_ScalesTheSameDraw()
    {
        FishingRod rod = ShippedConfig.Fishing.Rods[0];
        for (ulong seed = 0; seed < 200; seed++)
        {
            DeterministicRandom draw = new(seed);
            float seconds = rod.MinWaitSeconds + (draw.NextFloat() * (rod.MaxWaitSeconds - rod.MinWaitSeconds));
            DeterministicRandom dry = new(seed);
            DeterministicRandom wet = new(seed);

            FishingTable.RollWaitTicks(in rod, inRain: false, 0.5f, TickRate, ref dry).Should().Be((ulong)MathF.Ceiling(seconds * TickRate));
            FishingTable.RollWaitTicks(in rod, inRain: true, 0.5f, TickRate, ref wet).Should().Be((ulong)MathF.Ceiling(seconds * 0.5f * TickRate));
        }
    }

    [Theory]
    [InlineData(Window - 1, false, false)]
    [InlineData(Window, false, true)]
    [InlineData(Window + 1, true, true)]
    public void Window_AroundItsLastTick_StillTakesAReelTheTickWouldEnd(ulong sinceBite, bool tooLate, bool ends)
    {
        ShippedConfig.Fishing.IsTooLateToReel(sinceBite, TickRate).Should().Be(tooLate);
        ShippedConfig.Fishing.EndsBite(sinceBite, TickRate).Should().Be(ends);
    }
}
