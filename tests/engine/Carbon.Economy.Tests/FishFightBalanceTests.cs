// Copyright (c) 2026 PPN Systems. All rights reserved.

using System.Collections.Generic;
using System.Linq;
using Carbon.Economy.Fishing;
using Carbon.Items.Definitions;
using Carbon.Primitives.Random;
using Carbon.Simulation.Fishing;
using FluentAssertions;
using Xunit;
using Xunit.Abstractions;

namespace Carbon.Economy.Tests;

/// <summary>How hard the shipped fish are to land (ADR-208 D6), on the least rod that catches each.</summary>
public sealed class FishFightBalanceTests(ITestOutputHelper output)
{
    private const int Contests = 400;

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void Draw_EveryFishOnEveryRod_IsNeverWonByLeavingTheActionAsItIs(bool held)
    {
        FishingTable table = ShippedConfig.Fishing;
        DeterministicRandom random = new(380UL);
        foreach (FishSpec fish in table.Fish)
        {
            for (int rank = fish.MinRodRank; rank < table.Rods.Length; rank++)
            {
                FishingRod rod = table.Rods[rank];
                for (int i = 0; i < Contests; i++)
                {
                    FishFightSetup setup = FishFightPath.Draw(table, in rod, in fish, ref random);
                    FishFightState state = FishFightRule.Start(setup);
                    while (state.Outcome == FishFightOutcome.Running)
                    {
                        FishFightRule.Step(setup, ref state, held);
                    }

                    state.Outcome.Should().Be(FishFightOutcome.Lost, $"fish {fish.ItemId} on rod {rank}, draw {i}");
                }
            }
        }
    }

    [Fact]
    public void Draw_EveryFishOnItsLeastRod_EasiestAreWonNearlyAlwaysAndHardestSometimes()
    {
        FishingTable table = ShippedConfig.Fishing;
        DeterministicRandom random = new(380UL);
        List<(FishSpec Fish, double Won, double Seconds)> played = [];
        foreach (FishSpec fish in table.Fish)
        {
            FishingRod rod = table.Rods[fish.MinRodRank];
            int won = 0;
            long steps = 0;
            int perfect = 0;
            for (int i = 0; i < Contests; i++)
            {
                FishFightState end = FishPlayer.Play(FishFightPath.Draw(table, in rod, in fish, ref random), ref random);
                won += end.Outcome == FishFightOutcome.Landed ? 1 : 0;
                perfect += end.IsPerfect ? 1 : 0;
                steps += end.Step;
            }

            double seconds = (double)steps / Contests / FishFightRule.StepsPerSecond;
            ShippedConfig.Items.TryGet(fish.ItemId, out ItemCatalogEntry? item).Should().BeTrue();
            output.WriteLine(
                $"{item!.Code,-20} difficulty {fish.Difficulty,3} {fish.Temperament,-8} won {(double)won / Contests,6:P1} " +
                $"perfect {(double)perfect / Contests,6:P1} {seconds,5:F1} s");
            played.Add((fish, (double)won / Contests, seconds));
        }

        played.Where(p => p.Fish.Difficulty <= 20).Should().NotBeEmpty().And.OnlyContain(p => p.Won >= 0.98, "an easy fish is landed at the first try");
        played.MaxBy(p => p.Fish.Difficulty).Won.Should().BeInRange(0.15, 0.6, "the hardest fish is landed sometimes");
        played.Should().OnlyContain(p => p.Won >= 0.15, "every fish can be landed");

        // What a typical contest takes, over what bites on the best rod, is what prices are judged by.
        double weight = played.Sum(p => p.Fish.Weight);
        double typical = played.Sum(p => p.Fish.Weight * p.Seconds) / weight;
        output.WriteLine($"weighted mean contest {typical:F2} s, typicalSeconds {table.TypicalFightSeconds} s");
        ((double)table.TypicalFightSeconds).Should().BeApproximately(typical, 1.0);
    }
}
