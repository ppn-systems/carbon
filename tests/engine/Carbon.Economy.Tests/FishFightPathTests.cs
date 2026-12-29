// Copyright (c) 2026 PPN Systems. All rights reserved.

using Carbon.Economy.Fishing;
using Carbon.Primitives.Random;
using Carbon.Simulation.Fishing;
using FluentAssertions;
using Xunit;

namespace Carbon.Economy.Tests;

/// <summary>The draw of last resort of a contest (ADR-208 D4), which is sent without being played through.</summary>
public sealed class FishFightPathTests
{
    private const int Streams = 100;

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void DrawOutOfReach_OnEveryRodAndFish_IsLostWithoutPlaying(bool held)
    {
        FishingTable table = ShippedConfig.Fishing;

        foreach (FishingRod rod in table.Rods)
        {
            foreach (FishSpec fish in table.Fish)
            {
                for (ulong stream = 1; stream <= Streams; stream++)
                {
                    DeterministicRandom random = new(stream);
                    FishFightSetup setup = FishFightPath.DrawOutOfReach(table, in rod, in fish, ref random);

                    FishFightState state = FishFightRule.Start(setup);
                    while (state.Outcome == FishFightOutcome.Running)
                    {
                        FishFightRule.Step(setup, ref state, held);
                    }

                    state.Outcome.Should().Be(
                        FishFightOutcome.Lost, $"rod {rod.ItemId}, fish {fish.ItemId}, stream {stream}, held {held}");
                }
            }
        }
    }
}
