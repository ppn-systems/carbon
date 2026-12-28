// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Collections.Generic;
using System.Globalization;
using Carbon.Simulation.Fishing;
using Carbon.Testing;
using FluentAssertions;
using Xunit;

namespace Carbon.Simulation.Tests;

/// <summary>The one rule of a fishing contest and the pace it is held to (ADR-208 D2, D3, D5).</summary>
public sealed class FishFightRuleTests
{
    private const int Zone = 3000;

    private static FishFightSetup Setup(params FishMove[] moves) => new()
    {
        ZoneSize = Zone,
        MarkStart = Zone / 2,
        GaugeStart = 3000,
        Fill = 56,
        Drain = 56,
        GraceSteps = 30,
        MaxSteps = 1200,
        Rise = 56,
        Fall = 44,
        TopSpeed = 400,
        Bounce = 350,
        Moves = moves,
    };

    [Fact]
    public void Step_ARecordedContest_EndsTheSameStepByStep()
    {
        FishFightSetup setup = Setup(new(1500, 24), new(8200, 40), new(8200, 20), new(2400, 35), new(6000, 30));
        FishFightState state = FishFightRule.Start(setup);
        List<string> trace = [];
        while (state.Outcome == FishFightOutcome.Running)
        {
            FishFightRule.Step(setup, ref state, held: state.Step % 16 < 9);
            if (state.Step % 60 == 0 || state.Outcome != FishFightOutcome.Running)
            {
                trace.Add(string.Create(
                    CultureInfo.InvariantCulture, $"{state.Step} {state.Zone} {state.Speed} {state.Mark} {state.Gauge} {state.Outcome}"));
            }
        }

        trace.Should().Equal(s_recorded);
    }

    // Step, zone, speed, mark, gauge and outcome. A change here changes what every player feels.
    private static readonly string[] s_recorded =
    [
        "60 6736 -132 8012 2440 Running", "120 6776 336 2411 3224 Running", "180 5768 112 6000 2888 Running",
        "240 5656 -112 6000 4008 Running", "300 5840 64 6000 5128 Running", "360 5320 140 6000 6248 Running",
        "420 5096 -84 6000 7368 Running", "480 5768 -308 6000 8488 Running", "527 5768 -68 6000 10000 Landed",
    ];

    [Fact]
    public void Step_WhileTheZoneCoversTheMark_FillsTheGaugeToACatch()
    {
        FishFightSetup setup = Setup();
        FishFightState state = FishFightRule.Start(setup);
        while (state.Outcome == FishFightOutcome.Running)
        {
            int before = state.Gauge;
            FishFightRule.Step(setup, ref state, held: false);
            FishFightRule.Covers(setup, in state).Should().BeTrue("the mark rests inside the resting zone");
            state.Gauge.Should().Be(Math.Min(FishFightRule.Full, before + setup.Fill));
        }

        state.Outcome.Should().Be(FishFightOutcome.Landed);
        state.Step.Should().Be(125);
        state.IsPerfect.Should().BeTrue();
    }

    [Fact]
    public void Step_NeverHeldUnderAFishAbove_LosesAfterTheGraceAndTheGauge()
    {
        FishFightSetup setup = Setup(new FishMove(8000, 1));
        FishFightState state = FishFightRule.Start(setup);
        while (state.Outcome == FishFightOutcome.Running)
        {
            FishFightRule.Step(setup, ref state, held: false);
            if (state.Step <= setup.GraceSteps)
            {
                state.Gauge.Should().Be(setup.GaugeStart, "the first second drains nothing");
            }
        }

        state.Outcome.Should().Be(FishFightOutcome.Lost);
        state.Step.Should().Be(30 + 54);
        state.IsPerfect.Should().BeFalse();
    }

    [Theory]
    [InlineData(1UL)]
    [InlineData(2UL)]
    [InlineData(380UL)]
    public void Step_WhateverIsPressed_KeepsTheZoneOnTheTrack(ulong seed)
    {
        FishFightSetup setup = Setup() with { Fill = 0, Drain = 0, MaxSteps = 5000 };
        FishFightState state = FishFightRule.Start(setup);
        Primitives.Random.DeterministicRandom random = new(seed);
        bool held = false;
        int lowest = Zone;
        int highest = 0;
        while (state.Outcome == FishFightOutcome.Running)
        {
            held = random.NextFloat() < 0.04f ? !held : held;
            FishFightRule.Step(setup, ref state, held);
            state.Zone.Should().BeInRange(0, FishFightRule.Track - Zone);
            lowest = Math.Min(lowest, state.Zone);
            highest = Math.Max(highest, state.Zone);
        }

        (lowest, highest).Should().Be((0, FishFightRule.Track - Zone), "both ends were reached");
    }

    [Fact]
    public void Step_AZoneThatFallsFast_BouncesAndThenRests()
    {
        FishFightSetup setup = Setup() with { Fill = 0, Drain = 0 };
        FishFightState state = FishFightRule.Start(setup);
        for (int i = 0; i < 30; i++)
        {
            FishFightRule.Step(setup, ref state, held: true);
        }

        bool bounced = false;
        for (int i = 0; i < 300; i++)
        {
            FishFightRule.Step(setup, ref state, held: false);
            bounced |= state.Zone == 0 && state.Speed > 0;
        }

        bounced.Should().BeTrue();
        state.Zone.Should().Be(0);
        state.Speed.Should().BeInRange(-setup.Fall, 0);
    }

    [Fact]
    public void IsPerfect_AfterTheZoneLeftTheMarkOnce_IsFalseForACatch()
    {
        // The mark leaves the resting zone for one step and comes back.
        FishFightSetup setup = Setup(new(1500, 5), new(9000, 1), new(1500, 1));
        FishFightState state = FishFightRule.Start(setup);
        while (state.Outcome == FishFightOutcome.Running)
        {
            FishFightRule.Step(setup, ref state, held: false);
        }

        state.Outcome.Should().Be(FishFightOutcome.Landed);
        state.IsPerfect.Should().BeFalse();
    }

    [Fact]
    public void Step_ADecidedContest_DoesNotChange()
    {
        FishFightSetup setup = Setup();
        FishFightState state = FishFightRule.Start(setup);
        while (state.Outcome == FishFightOutcome.Running)
        {
            FishFightRule.Step(setup, ref state, held: false);
        }

        FishFightState decided = state;
        FishFightRule.Step(setup, ref state, held: true);

        state.Should().Be(decided);
    }

    [Fact]
    public void Step_AllocatesNothing()
    {
        FishFightSetup setup = Setup(new(8200, 40), new(2400, 35)) with { Fill = 0, Drain = 0, MaxSteps = int.MaxValue };
        FishFightState state = FishFightRule.Start(setup);

        AllocationResult window = AllocationProbe.Measure(1000, warmupIterations: 100, i => FishFightRule.Step(setup, ref state, (i & 8) != 0));

        window.Bytes.Should().Be(0, $"a step allocates nothing ({window})");
    }

    [Theory]
    [InlineData(10, 5, 0, FishBatchVerdict.Taken, 15)]
    [InlineData(10, 6, 0, FishBatchVerdict.TooEarly, 10)]
    [InlineData(10, 6, 1, FishBatchVerdict.Taken, 16)]
    [InlineData(9, 5, 30, FishBatchVerdict.OutOfOrder, 10)]
    [InlineData(11, 5, 30, FishBatchVerdict.OutOfOrder, 10)]
    public void Take_ABatch_IsTakenOnlyInOrderAndNotAheadOfTime(int first, int count, int elapsed, FishBatchVerdict verdict, int step)
    {
        FishFightSetup setup = Setup();
        FishFightState state = FishFightRule.Start(setup);
        FishFightReferee.Take(setup, ref state, 0, 10, 0UL, elapsed: 0).Should().Be(FishBatchVerdict.Taken);

        FishFightReferee.Take(setup, ref state, first, count, 0UL, elapsed).Should().Be(verdict);

        state.Step.Should().Be(step);
    }

    [Fact]
    public void Take_Batches_PlayTheSameContestAsSingleSteps()
    {
        FishFightSetup setup = Setup(new(8200, 40), new(2400, 35));
        const ulong Held = 0b1111_1100_0000_1111_0011UL;
        FishFightState stepped = FishFightRule.Start(setup);
        for (int i = 0; i < 20; i++)
        {
            FishFightRule.Step(setup, ref stepped, (Held & (1UL << i)) != 0);
        }

        FishFightState batched = FishFightRule.Start(setup);
        FishFightReferee.Take(setup, ref batched, 0, 20, Held, elapsed: 20);

        batched.Should().Be(stepped);
    }

    [Theory]
    [InlineData(90, false)]
    [InlineData(91, true)]
    public void IsBehind_MoreThanThreeSeconds_Loses(long elapsed, bool behind)
    {
        FishFightState state = FishFightRule.Start(Setup());

        FishFightReferee.IsBehind(in state, elapsed).Should().Be(behind);
    }
}
