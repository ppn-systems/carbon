// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using Carbon.Abstractions.World;
using FluentAssertions;
using NSubstitute;
using Xunit;

namespace Carbon.LoadBots.Tests;

/// <summary>Only ticks after the warm-up, with players in the world, are timed.</summary>
public sealed class TimedTickLoopTests
{
    [Fact]
    public void Measure_LeavesOutTheWarmUpAndTheTicksOfAnEmptyWorld()
    {
        SteppedTime time = new();
        IWorldSimulationLoop world = Substitute.For<IWorldSimulationLoop>();
        world.TickRate.Returns((ushort)30);
        bool players = false;
        TimedTickLoop loop = new(world, TimeSpan.FromSeconds(10), () => players, time);

        loop.StepFixedTick();
        players = true;
        loop.StepFixedTick();
        time.Ticks += TimeSpan.FromSeconds(9).Ticks;
        loop.StepFixedTick();
        time.Ticks += TimeSpan.FromSeconds(1).Ticks;
        loop.StepFixedTick();
        players = false;
        loop.StepFixedTick();

        loop.Measure().Count.Should().Be(1);
        world.Received(5).StepFixedTick();
    }

    private sealed class SteppedTime : TimeProvider
    {
        public long Ticks { get; set; } = 1;

        public override long TimestampFrequency => TimeSpan.TicksPerSecond;

        public override long GetTimestamp() => this.Ticks;
    }
}
