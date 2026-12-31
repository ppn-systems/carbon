// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Linq;
using System.Numerics;
using Carbon.Contracts.Maps.Building;
using Carbon.Desktop.Audio.Tracking;
using Carbon.Maps.Biomes;
using Carbon.Maps.Hydrology;
using FluentAssertions;
using Xunit;

namespace Carbon.Desktop.Tests.Sounds;

/// <summary>Animals are called and boats wash (prompt 337 D7).</summary>
public sealed class RideSoundTests
{
    private const ushort Horse = 440;

    private readonly SoundHarness _harness = new();

    [Fact]
    public void A_mount_is_called_once()
    {
        this.Ride(0);
        this.Ride(Horse);
        this.Ride(Horse);
        this.Calls.Should().Be(1);

        // Off and on again at once: the same rider calls no second one yet.
        this.Ride(0);
        this.Ride(Horse);
        this.Calls.Should().Be(1);

        this.Ride(0);
        _harness.Step(40);
        this.Ride(Horse);
        this.Calls.Should().Be(2);
    }

    [Fact]
    public void A_hero_who_is_found_on_an_animal_calls_none()
    {
        this.Ride(Horse);
        _harness.Step(5);

        this.Calls.Should().Be(0);
    }

    [Fact]
    public void Another_who_gets_on_is_heard_and_one_who_rides_into_sight_is_not()
    {
        this.Pass(9, 0);
        this.Pass(9, Horse);
        this.Pass(9, Horse);
        this.Calls.Should().Be(1);

        _harness.World.Passers = default;
        _harness.Step();
        this.Pass(9, Horse);
        this.Pass(10, Horse);
        this.Calls.Should().Be(1, "who comes into sight is no news");
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public void A_boat_that_lies_still_is_silent(bool own)
    {
        for (int i = 0; i < 40; i++)
        {
            this.Sail(own, 0f);
        }

        _harness.Sound.Started.Should().BeEmpty();

        // Half a boat's stride to the first wash, a whole one to the second.
        for (float way = 0f; way <= 220f; way += 2f)
        {
            this.Sail(own, way);
        }

        _harness.Sound.Started.Should().HaveCount(2).And.OnlyContain(name => name.StartsWith("boat_wash_", StringComparison.Ordinal));
    }

    private int Calls => _harness.Sound.Started.Count(name => name.StartsWith("mount_call_", StringComparison.Ordinal));

    private void Ride(ushort mount)
    {
        _harness.World.Stance = _harness.World.Stance with { Mount = mount };
        _harness.Step();
    }

    private void Pass(ulong id, ushort mount)
    {
        _harness.World.Passers = new[]
        {
            new Passer(id, Vector2.Zero, 0, false, mount, false, false, SwimState.Walking, BiomeKind.LushPlains, StructureKind.None),
        };
        _harness.Step();
    }

    private void Sail(bool own, float way)
    {
        if (own)
        {
            _harness.World.Stance = _harness.World.Stance with { Aboard = true, Position = new Vector2(way, 0f) };
        }
        else
        {
            _harness.World.Passers = new[]
            {
                new Passer(9, new Vector2(way, 0f), 0, false, 0, true, false, SwimState.Walking, BiomeKind.LushPlains, StructureKind.None),
            };
        }

        _harness.Step();
    }
}
