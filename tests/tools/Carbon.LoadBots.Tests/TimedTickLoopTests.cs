// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using Carbon.Abstractions.World;
using Carbon.Testing;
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
        ManualClock time = new();
        IWorldSimulationLoop world = Substitute.For<IWorldSimulationLoop>();
        world.TickRate.Returns((ushort)30);
        bool players = false;
        TimedTickLoop loop = new(world, TimeSpan.FromSeconds(10), () => players, time);

        loop.StepFixedTick();
        players = true;
        loop.StepFixedTick();
        time.Advance(TimeSpan.FromSeconds(9));
        loop.StepFixedTick();
        time.Advance(TimeSpan.FromSeconds(1));
        loop.StepFixedTick();
        players = false;
        loop.StepFixedTick();

        loop.Measure().Count.Should().Be(1);
        world.Received(5).StepFixedTick();
    }
}
