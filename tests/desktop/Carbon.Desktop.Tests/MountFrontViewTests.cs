// Copyright (c) 2026 PPN Systems. All rights reserved.

using System.Collections.Generic;
using System.Linq;
using System.Numerics;
using Carbon.Desktop.Rendering.World.Actors.Mounts;
using Carbon.Desktop.VectorArt.Compiled;
using Carbon.Graphics.Animation.Directions;
using FluentAssertions;
using Xunit;

namespace Carbon.Desktop.Tests;

/// <summary>A mount seen from the front and from behind: its rider stays readable and its hooves stay down (prompt 285, D6 and D7).</summary>
public sealed class MountFrontViewTests
{
    // Heights above the rider's foot, in world units: the crown of the head, and four art pixels below the shoulders.
    private const float Crown = 31f;
    private const float Chest = 14f;

    // Half the width of the rider's chest.
    private const float HalfChest = 3.5f;

    // Three art pixels: how high the lowest hoof may leave the line the animal stands on.
    private const float HoofRoom = 3f * MountStage.ArtPixel;

    [Theory]
    [InlineData(440U)]
    [InlineData(441U)]
    [InlineData(442U)]
    public void A_rider_from_the_front_shows_head_and_chest(uint item)
    {
        MountStage stage = new();
        MountScene scene = stage.Frame(MountStage.Mount(item), 10f, Direction8.South);
        using HeadlessGeometry front = new(MountStage.ArtPixel);
        MountPresenter.DrawFront(front.Batch, in scene);

        HashSet<(int X, int Y)> covered = [.. MountStage.Cells(front, scene.RiderFoot)
            .Where(c => c.X is >= (int)(-HalfChest * 2) and < (int)(HalfChest * 2))
            .Where(c => c.Y >= (int)(-Crown * 2) && c.Y < (int)(-Chest * 2))];

        covered.Should().BeEmpty("the animal's head stays under the rider's chest");
    }

    [Theory]
    [InlineData(440U, Direction8.South)]
    [InlineData(440U, Direction8.North)]
    [InlineData(441U, Direction8.South)]
    [InlineData(441U, Direction8.North)]
    [InlineData(442U, Direction8.South)]
    [InlineData(442U, Direction8.North)]
    public void A_galloping_hoof_stays_near_its_shadow(uint item, Direction8 direction)
    {
        CompiledRideArt mount = MountStage.Mount(item);
        MountStage stage = new();
        Vector2 velocity = new(0f, (direction == Direction8.South ? 1f : -1f) * MountStage.GallopSpeed(1.8f));
        float highest = 0f;

        for (int frame = 0; frame < 180; frame++)
        {
            MountScene scene = stage.Frame(mount, 10f + (frame / 120f), direction, velocity);
            using HeadlessGeometry drawn = stage.Draw(in scene);
            float lowest = MountStage.Cells(drawn, scene.Origin).Max(c => c.Y + 1) * 0.5f;
            highest = float.Max(highest, -lowest);
        }

        highest.Should().BeLessThanOrEqualTo(HoofRoom);
    }
}
