// Copyright (c) 2026 PPN Systems. All rights reserved.

using System.Numerics;
using Carbon.Desktop.Rendering.World.Actors.Mounts;
using Carbon.Desktop.VectorArt.Compiled;
using Carbon.Desktop.VectorArt.Compiled.Rigs;
using Carbon.Graphics.Animation.Directions;
using FluentAssertions;
using Xunit;

namespace Carbon.Desktop.Tests;

/// <summary>Prompt 188: where a rider is, from the saddle, the animal's back and the change under way.</summary>
public sealed class RiderPlaceTests
{
    private static readonly Vector2 s_ground = new(200f, 200f);

    private static CompiledRideArt Horse => MountStage.Mount(440U);

    private static RiderPlaceInput Ridden(RigView view = RigView.Front, bool mirrored = false) =>
        new(Horse, view, mirrored, s_ground, BackNow: 0f, BackLate: 0f, Carries: true, Galloping: false, Change: null);

    private static MountChangeSample Sample(MountChangeKind kind, float seated, float hop = 0f, bool sitting = false) =>
        new(kind, Horse, s_ground, Direction8.East, Alpha: 1f, Height: 1f, Dip: 0f, seated, hop, sitting, Rear: 0f, Run: 0f, Dust: -1f);

    [Theory]
    [InlineData((int)RigView.Front, "ride")]
    [InlineData((int)RigView.Back, "ride")]
    [InlineData((int)RigView.Side, "ride_side")]
    public void Rider_RestsTheirHipsOnTheSeat(int side, string clip)
    {
        RigView view = (RigView)side;

        RiderPlace place = RiderPlace.Of(Ridden(view));

        (place.Foot + new Vector2(0f, -RiderSeat.HipHeight)).Should().Be(s_ground + RiderSeat.Of(Horse, view, false));
        place.Clip.Should().Be(clip);
        place.Tilt.Should().Be(0f);
    }

    [Theory]
    [InlineData(4f)]
    [InlineData(-4f)]
    public void Rider_NeverTrailsTheBackByMoreThanTheSlack(float late)
    {
        RiderPlace calm = RiderPlace.Of(Ridden());

        RiderPlace trailing = RiderPlace.Of(Ridden() with { BackLate = late });

        float moved = trailing.Foot.Y - calm.Foot.Y;
        moved.Should().BeApproximately(float.CopySign(RiderPlace.BounceSlack, late), 0.001f);
    }

    [Theory]
    [InlineData(false, 1f)]
    [InlineData(true, -1f)]
    public void Rider_LeansForwardOnlyFromTheSideAtTheGallop(bool mirrored, float sign)
    {
        RiderPlaceInput side = Ridden(RigView.Side, mirrored) with { Galloping = true };

        RiderPlace.Of(side).Tilt.Should().Be(sign * RiderSeat.GallopLean);
        RiderPlace.Of(side with { View = RigView.Front }).Tilt.Should().Be(0f);
        RiderPlace.Of(side with { Carries = false }).Tilt.Should().Be(0f);
    }

    [Fact]
    public void Rider_WhoIsNotSeatedYet_StandsOnTheGroundInTheirOwnClip_AndHopsFromThere()
    {
        RiderPlace place = RiderPlace.Of(Ridden() with { Change = Sample(MountChangeKind.Mount, seated: 0f, hop: 7f) });

        place.Foot.Should().Be(s_ground - new Vector2(0f, 7f));
        place.Clip.Should().BeNull();
    }

    [Fact]
    public void ThrownRider_ArcsBackwards_ThenSitsWhereTheyLanded()
    {
        RiderPlaceInput thrown = Ridden() with { Carries = false };

        RiderPlace flying = RiderPlace.Of(thrown with { Change = Sample(MountChangeKind.Thrown, seated: 0.5f) });
        RiderPlace down = RiderPlace.Of(thrown with { Change = Sample(MountChangeKind.Thrown, seated: 0f, sitting: true) });

        flying.Foot.X.Should().BeLessThan(s_ground.X, "they face east, so they are thrown west");
        down.Foot.Should().Be(s_ground);
        down.Clip.Should().Be("sit");
    }
}
