// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Numerics;
using System.Text.Json.Nodes;
using Carbon.Desktop.Rendering.World.Actors;
using Carbon.Desktop.VectorArt;
using Carbon.Desktop.VectorArt.Animation;
using Carbon.Graphics.Animation.Directions;
using Carbon.Testing;
using FluentAssertions;
using Xunit;

namespace Carbon.Desktop.Tests;

/// <summary>Prompt 188: what a mount and its rider look like, and what they cost a frame.</summary>
public sealed class MountLookTests
{
    private static readonly uint[] s_items = [440U, 441U, 442U];
    private static readonly Direction8[] s_views = [Direction8.East, Direction8.South, Direction8.North];

    private static CompiledVectorRig Hero =>
        MountStage.Art.TryGetCharacterRig("characters/base_hero.cvg.json", out CompiledVectorRig? hero) ? hero : throw new InvalidOperationException("no hero");

    [Theory]
    [InlineData(440U)]
    [InlineData(441U)]
    [InlineData(442U)]
    public void FromTheSide_TheFarLegLiesInsideTheNearOne(uint item)
    {
        MountScene scene = new MountStage().Frame(MountStage.Mount(item), 10f);

        using HeadlessGeometry farLeg = MountStage.Figure(Hero, in scene, VectorBoneId.LegLeft);
        using HeadlessGeometry nearLeg = MountStage.Figure(Hero, in scene, VectorBoneId.LegRight);
        HashSet<(int X, int Y)> far = MountStage.Cells(farLeg, MountStage.Foot);
        HashSet<(int X, int Y)> near = MountStage.Cells(nearLeg, MountStage.Foot);

        far.Count(c => !Around(near, c, 4)).Should().BeLessThanOrEqualTo(far.Count / 20, "the far leg shows nowhere beside the near one");
    }

    [Theory]
    [InlineData(440U)]
    [InlineData(441U)]
    [InlineData(442U)]
    public void FromTheSide_NothingInFrontCoversTheNearBoot(uint item)
    {
        MountStage stage = new();
        MountScene scene = stage.Frame(MountStage.Mount(item), 10f);
        using HeadlessGeometry front = new(MountStage.ArtPixel);
        MountPresenter.DrawFront(front.Batch, in scene);

        using HeadlessGeometry nearLeg = MountStage.Figure(Hero, in scene, VectorBoneId.LegRight);
        HashSet<(int X, int Y)> leg = MountStage.Cells(nearLeg, MountStage.Foot);
        int lowest = leg.Max(c => c.Y);
        HashSet<(int X, int Y)> boot = [.. leg.Where(c => c.Y > lowest - 6)];

        boot.Count(MountStage.Cells(front, MountStage.Foot).Contains).Should().BeLessThanOrEqualTo(boot.Count / 4);
    }

    [Fact]
    public void Stag_PutsNothingInFrontOfTheRidersFace()
    {
        foreach (Direction8 direction in s_views)
        {
            MountStage stage = new();
            MountScene scene = stage.Frame(MountStage.Mount(442U), 10f, direction);
            using HeadlessGeometry front = new(MountStage.ArtPixel);
            MountPresenter.DrawFront(front.Batch, in scene);
            using HeadlessGeometry figure = MountStage.Figure(Hero, in scene, VectorBoneId.Head);
            HashSet<(int X, int Y)> head = MountStage.Cells(figure, MountStage.Foot);

            int covered = head.Count(MountStage.Cells(front, MountStage.Foot).Contains);

            covered.Should().BeLessThanOrEqualTo(head.Count / 50, $"{direction}");
        }
    }

    [Fact]
    public void TheThreeAnimals_DifferInSolidBlack_OnEverySide()
    {
        foreach (Direction8 direction in s_views)
        {
            HashSet<(int X, int Y)>[] shapes = [.. s_items.Select(item =>
            {
                MountStage stage = new();
                MountScene scene = stage.Frame(MountStage.Mount(item), 10f, direction);
                using HeadlessGeometry drawn = stage.Draw(in scene);
                return MountStage.Cells(drawn, MountStage.Foot);
            })];

            for (int a = 0; a < shapes.Length; a++)
            {
                for (int b = a + 1; b < shapes.Length; b++)
                {
                    float differing = shapes[a].Except(shapes[b]).Count() + shapes[b].Except(shapes[a]).Count();
                    (differing / shapes[a].Union(shapes[b]).Count()).Should().BeGreaterThan(0.15f, $"{direction}: animals {a} and {b}");
                }
            }
        }
    }

    [Theory]
    [InlineData("brown_horse")]
    [InlineData("grey_wolf")]
    [InlineData("forest_stag")]
    public void SideView_TakesAtMost26Shapes(string id)
    {
        string folder = Path.Combine(RepositoryPaths.Root, "resources", "art", "mounts");

        int shapes = new[] { id + ".cvg.json", id + "_front.cvg.json" }
            .SelectMany(file => JsonNode.Parse(File.ReadAllText(Path.Combine(folder, file)))!["shapes"]!.AsArray())
            .Count(shape => shape!["facing"]!.GetValue<string>() == "side");

        shapes.Should().BeLessThanOrEqualTo(26);
    }

    [Theory]
    [InlineData(440U)]
    [InlineData(441U)]
    [InlineData(442U)]
    public void SideView_TakesAtMost900Vertices(uint item)
    {
        MountStage stage = new();
        MountScene scene = stage.Frame(MountStage.Mount(item), 10f);

        using HeadlessGeometry drawn = stage.Draw(in scene);

        drawn.VertexCount.Should().BeLessThanOrEqualTo(900);
    }

    [Fact]
    public void TwentyRiders_Over600Frames_AllocateNothing()
    {
        MountStage stage = new();
        using HeadlessGeometry geometry = new(MountStage.ArtPixel);
        CompiledMountArt[] mounts = [MountStage.Mount(440U), MountStage.Mount(441U), MountStage.Mount(442U)];
        float time = 10f;

        // Warm up: the trackers make their entries, standing and moving.
        for (int frame = 0; frame < 240; frame++)
        {
            Ride(stage, geometry, mounts, frame, time += 1f / 60f);
        }

        long before = GC.GetAllocatedBytesForCurrentThread();
        for (int frame = 0; frame < 600; frame++)
        {
            Ride(stage, geometry, mounts, frame, time += 1f / 60f);
        }

        (GC.GetAllocatedBytesForCurrentThread() - before).Should().Be(0);
    }

    [Fact]
    public void TwentyRiders_FromTheSide_TakeAtMost18000Vertices()
    {
        MountStage stage = new();
        using HeadlessGeometry geometry = new(MountStage.ArtPixel);
        for (ulong rider = 1UL; rider <= 20UL; rider++)
        {
            MountScene scene = stage.Frame(MountStage.Mount(440U + (uint)(rider % 3UL)), 10f, rider: rider);
            MountPresenter.DrawBehind(geometry.Batch, in scene);
            MountPresenter.DrawFront(geometry.Batch, in scene);
        }

        geometry.VertexCount.Should().BeLessThanOrEqualTo(18000);
    }

    private static void Ride(MountStage stage, HeadlessGeometry geometry, CompiledMountArt[] mounts, int frame, float time)
    {
        geometry.Clear();
        for (ulong rider = 1UL; rider <= 20UL; rider++)
        {
            Vector2 velocity = frame / 120 % 2 == 0 ? Vector2.Zero : new Vector2(360f, 0f);
            MountScene scene = stage.Frame(mounts[(int)(rider % 3UL)], time, s_views[(int)(rider % 3UL)], velocity, rider: rider);
            MountPresenter.DrawBehind(geometry.Batch, in scene);
            MountPresenter.DrawFront(geometry.Batch, in scene);
        }
    }

    // Whether any cell within `reach` half units of the given one is in the set.
    private static bool Around(HashSet<(int X, int Y)> cells, (int X, int Y) cell, int reach)
    {
        for (int y = -reach; y <= reach; y++)
        {
            for (int x = -reach; x <= reach; x++)
            {
                if (cells.Contains((cell.X + x, cell.Y + y)))
                {
                    return true;
                }
            }
        }

        return false;
    }
}
