// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Numerics;
using Carbon.Desktop.Rendering.Overlays;
using Carbon.Desktop.VectorArt;
using Carbon.Graphics.Animation.Directions;
using Carbon.Graphics.Batching.Common;
using FluentAssertions;
using Xunit;

namespace Carbon.Desktop.Tests;

/// <summary>Prompt 384: seen from the front, the sail boat's rig is part of its hull (docs/art/look.md, "Water").</summary>
public sealed class SailRigTests
{
    // The hero's head, above their seat: how high it reaches at most.
    private const float HeadAboveSeat = 40f;

    private static readonly Vector2 s_boat = new(200f, 200f);

    [Fact]
    public void The_sail_seen_from_the_front_hangs_evenly_about_the_middle_of_the_hull()
    {
        CompiledRideArt boat = BoatStage.Boat(BoatStage.Sailing);

        RectangleF rig = SailOutline.World(boat, s_boat, Direction8.South);

        MathF.Abs(rig.X + (rig.Width * 0.5f) - s_boat.X).Should().BeLessThanOrEqualTo(2f, "the mast stands near the middle");
    }

    [Fact]
    public void The_sail_seen_from_the_front_hangs_above_the_head_of_the_sailor()
    {
        CompiledRideArt boat = BoatStage.Boat(BoatStage.Sailing);

        RectangleF rig = SailOutline.World(boat, s_boat, Direction8.South);

        float scale = boat.Behind.WorldHeight / boat.Behind.DesignHeight;
        float head = s_boat.Y + ((boat.SeatSouth.Y - HeadAboveSeat) * scale);
        (rig.Y + rig.Height).Should().BeLessThan(head);
    }
}
