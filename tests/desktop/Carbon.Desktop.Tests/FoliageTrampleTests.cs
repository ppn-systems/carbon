// Copyright (c) 2026 PPN Systems. All rights reserved.

using System.Numerics;
using Carbon.Desktop.Rendering.Atmospherics.Particles;
using Carbon.Maps.Props;
using FluentAssertions;
using Xunit;

namespace Carbon.Desktop.Tests;

/// <summary>
/// Low vegetation bends away from actors walking through it (FoliageTrample): a quadratic falloff within 18 world
/// units, clamped to 5 units, and rigid trees and rocks that never bend.
/// </summary>
public sealed class FoliageTrampleTests
{
    private static readonly Vector2 s_bush = new(100f, 100f);

    [Fact]
    public void Bend_ActorOnLeft_BendsRight()
    {
        Vector2[] feet = [new Vector2(95f, 100f)];

        float bend = FoliageTrample.Bend(s_bush, feet);

        bend.Should().BeGreaterThan(0f, "the plant is pushed east, away from an actor on its west side");
    }

    [Fact]
    public void Bend_ActorOutsideRadius_IsZero()
    {
        Vector2[] feet = [new Vector2(70f, 100f)];

        float bend = FoliageTrample.Bend(s_bush, feet);

        bend.Should().Be(0f, "an actor 30 units away is beyond the 18-unit trample radius");
    }

    [Fact]
    public void Bend_ManyActors_ClampedToMax()
    {
        Vector2[] feet = new Vector2[20];
        for (int i = 0; i < feet.Length; i++)
        {
            feet[i] = new Vector2(99f, 100f);
        }

        float bend = FoliageTrample.Bend(s_bush, feet);

        bend.Should().Be(FoliageTrample.DefaultMaxBend, "a crowd of actors bends a plant no further than the clamp");
    }

    [Fact]
    public void IsTrampleable_Rock_IsFalse() =>
        FoliageTrample.IsTrampleable(MapPropKind.Boulder).Should().BeFalse("rocks are rigid");

    [Fact]
    public void IsTrampleable_Bush_IsTrue() =>
        FoliageTrample.IsTrampleable(MapPropKind.Bush).Should().BeTrue("bushes bend with the wind and under feet");
}
