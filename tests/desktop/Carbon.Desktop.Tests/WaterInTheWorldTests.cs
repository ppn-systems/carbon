// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Collections.Generic;
using System.Linq;
using System.Numerics;
using Carbon.App.Abstractions.World.Views;
using Carbon.App.Hud.Status.Water;
using Carbon.App.Rendering.Atmospherics.Particles;
using Carbon.App.Rendering.Common.LightingAndWeather;
using Carbon.App.Rendering.Water;
using Carbon.App.Rendering.World.Actors.Badges;
using Carbon.App.Rendering.World.Boats;
using Carbon.App.Rendering.World.Terrain;
using Carbon.Desktop.Tests.Fakes;
using Carbon.Graphics.Animation.Directions;
using Carbon.Graphics.Batching.Common;
using Carbon.Graphics.Batching.Vertices;
using Carbon.Maps.Biomes;
using Carbon.Maps.Data;
using Carbon.Maps.Hydrology;
using Carbon.Maps.Streaming;
using Carbon.Testing;
using FluentAssertions;
using Xunit;

namespace Carbon.Desktop.Tests;

/// <summary>A body, a boat and the light on water (prompt 279).</summary>
public sealed class WaterInTheWorldTests
{
    private const float Pixel = 1.5f;
    private static readonly Vector2 s_foot = new(200f, 200f);
    private static readonly ColorRgba s_body = new(200, 40, 40, 255);
    private static readonly RectangleF s_view = new(0f, 0f, 640f, 360f);

    [Theory]
    [InlineData(SwimState.Wading, 0.4f, 12f)]
    [InlineData(SwimState.Swimming, 1f, 22f)]
    public void Water_tints_nothing_outside_the_body(SwimState state, float depth, float sink)
    {
        // A body of slanted and straight shapes that crosses the water line.
        Vector2[] triangles =
        [
            new(194f, 180f), new(208f, 182f), new(197f, 214f),
            new(190f, 196f), new(196f, 196f), new(193f, 212f),
            new(203f, 190f), new(212f, 208f), new(204f, 209f),
        ];
        using HeadlessGeometry geometry = new(Pixel);
        int mark = geometry.Batch.BeginVeil();
        for (int i = 0; i < triangles.Length; i += 3)
        {
            geometry.Batch.FillTriangle(triangles[i], triangles[i + 1], triangles[i + 2], s_body);
        }

        WadingRenderer.Wade wade = new(depth, sink, 9f, state);
        WadingRenderer.DrawFront(geometry.Batch, mark, art: null, FlatGround.Tile, s_foot, in wade, Vector2.Zero, Direction8.South, 1f, 1u, new WaterFeel(Plain: true));

        VertexColor[] vertices = geometry.Vertices.ToArray();
        ReadOnlySpan<ushort> indices = geometry.Indices;
        float px = Pixel;
        float tintedArea = 0f;
        for (int t = 0; t + 2 < indices.Length; t += 3)
        {
            VertexColor a = vertices[indices[t]];
            VertexColor b = vertices[indices[t + 1]];
            VertexColor c = vertices[indices[t + 2]];
            if ((a.Color & 0x00FFFFFFu) == (s_body.PackedValue & 0x00FFFFFFu) || (a.Color >> 24) != 255u)
            {
                continue; // the body's own colour, or the foam row
            }

            Vector2 middle = (a.Position + b.Position + c.Position) / 3f;
            Inside(triangles, middle).Should().BeTrue($"{middle} is tinted");
            middle.Y.Should().BeGreaterThan(s_foot.Y - px, "nothing above the line is tinted");
            tintedArea += MathF.Abs(((b.Position.X - a.Position.X) * (c.Position.Y - a.Position.Y)) - ((c.Position.X - a.Position.X) * (b.Position.Y - a.Position.Y))) * 0.5f;
        }

        tintedArea.Should().BeGreaterThan(50f, "what is under the line takes the water's colour");
        Area(geometry.Vertices, geometry.Indices).Should().BeGreaterThanOrEqualTo(
            Area(triangles) - 0.5f, "water is seen through: nothing under its surface is cut away, as it is in lava");
    }

    // The area of every opaque triangle, which the foam row only adds to.
    private static float Area(ReadOnlySpan<VertexColor> vertices, ReadOnlySpan<ushort> indices)
    {
        float area = 0f;
        for (int t = 0; t + 2 < indices.Length; t += 3)
        {
            if ((vertices[indices[t]].Color >> 24) == 255u)
            {
                area += Area([vertices[indices[t]].Position, vertices[indices[t + 1]].Position, vertices[indices[t + 2]].Position]);
            }
        }

        return area;
    }

    private static float Area(ReadOnlySpan<Vector2> triangles)
    {
        float area = 0f;
        for (int i = 0; i + 2 < triangles.Length; i += 3)
        {
            Vector2 ab = triangles[i + 1] - triangles[i];
            Vector2 ac = triangles[i + 2] - triangles[i];
            area += MathF.Abs((ab.X * ac.Y) - (ab.Y * ac.X)) * 0.5f;
        }

        return area;
    }

    [Fact]
    public void A_ring_is_broken_and_a_body_has_two_at_most()
    {
        Span<BodyRing> rings = stackalloc BodyRing[BodyRings.Most + 1];
        int most = 0;
        for (float time = 0f; time < 12f; time += 0.01f)
        {
            most = Math.Max(most, BodyRings.Resolve(time, 3u, moving: true, still: false, rings));
        }

        most.Should().Be(2);
        float covered = 0f;
        for (int arc = 0; arc < BodyRings.Arcs; arc++)
        {
            covered += BodyRings.Arc(arc).Sweep;
        }

        BodyRings.Arcs.Should().Be(4);
        covered.Should().BeApproximately(MathF.Tau * 0.6f, 0.001f, "gaps lie between the arcs");
        Vector2 radii = BodyRings.Radii(10f, 0.5f);
        radii.X.Should().Be(radii.Y * 2f);

        Born(moving: true).Should().BeApproximately(BodyRings.MovingEvery, 0.02f);
        Born(moving: false).Should().BeApproximately(BodyRings.RestingEvery, 0.02f);
    }

    [Theory]
    [InlineData(SwimState.Walking)]
    [InlineData(SwimState.Wading)]
    [InlineData(SwimState.Swimming)]
    public void No_water_is_drawn_in_screen_space(SwimState state)
    {
        WaterView water = new(state, WaterDepthTier.Medium, 0.3f, 30f, 30f);
        UnderwaterLook look = UnderwaterLook.For(in water, night: 0f);
        using HeadlessGeometry screen = new();
        VeilMotion motion = new(2f, Shafts: true, Still: false);

        UnderwaterFilterWidget.DrawGeometry(screen.Batch, in look, 1280, 720, in motion);

        screen.VertexCount.Should().Be(0);
    }

    [Fact]
    public void Bed_light_shows_only_while_diving()
    {
        ChunkWorld2D world = FlatGround.Water(0.5f);
        using HeadlessGeometry geometry = new(Pixel);
        WaterView swimming = new(SwimState.Swimming, WaterDepthTier.Deep, 0.5f, 30f, 30f);
        SeaBedPainter.Draw(geometry.Batch, in swimming, world, in s_view, 3f, default);
        geometry.VertexCount.Should().Be(0);

        WaterView diving = swimming with { SwimState = SwimState.Diving };
        SeaBedPainter.Draw(geometry.Batch, in diving, world, in s_view, 3f, default);

        geometry.VertexCount.Should().BeGreaterThan(0).And.BeLessThanOrEqualTo(1500);
        for (int x = 0; x < 6; x++)
        {
            SeaBedLight.Of(x, 2, FlatGround.Tile, 3f).Cells.Should().BeInRange(SeaBedLight.FewestCells, SeaBedLight.MostCells);
        }

        SeaBedLight now = SeaBedLight.Of(1, 1, FlatGround.Tile, 3f);
        Vector2.Distance(now.At, SeaBedLight.Of(1, 1, FlatGround.Tile, 3.5f).At).Should().BeApproximately(3f, 1.6f, "it drifts at 6 units a second");
    }

    [Fact]
    public void A_boat_on_sand_has_no_waterline()
    {
        BoatStage stage = new();
        _ = stage.Frame(BoatStage.Boat(BoatStage.Sailing), 10f);
        BoatScene scene = stage.Frame(BoatStage.Boat(BoatStage.Sailing), 12f);
        using HeadlessGeometry geometry = new(Pixel);

        BoatWaterPainter.DrawWaterline(geometry.Batch, in scene, FlatGround.Plain(16));
        geometry.VertexCount.Should().Be(0);
        BoatWake wake = new();
        for (int i = 0; i < 20; i++)
        {
            wake.Leave(1UL, s_foot + new Vector2(i * 6f, 0f), Vector2.UnitX, 20f, 10f);
        }

        BoatWakePainter.Draw(geometry.Batch, wake, FlatGround.Plain(16), 10.2f, still: false);
        geometry.VertexCount.Should().Be(0);

        BoatWaterPainter.DrawWaterline(geometry.Batch, in scene, FlatGround.Water(reach: 16));
        geometry.VertexCount.Should().BeGreaterThan(0).And.BeLessThanOrEqualTo(900);
    }

    [Fact]
    public void The_wake_opens_to_both_sides_and_leaves_the_middle_calm()
    {
        WakeMark mark = new(s_foot, Vector2.UnitX, 10f, 20f, 0f);

        WakeFoam near = WakeFoam.Of(in mark, 0f, 10f, still: false);
        WakeFoam far = WakeFoam.Of(in mark, 100f, 11f, still: false);

        (near.Port.Y - s_foot.Y).Should().BeApproximately(-(near.Starboard.Y - s_foot.Y), 0.001f);
        (MathF.Abs(far.Port.Y - near.Port.Y) / 0.65f).Should().BeApproximately(100f * MathF.Tan(14f * MathF.PI / 180f), 0.01f, "14 degrees to each side");
        near.Cells.Should().Be(WakeFoam.MostCells);
        far.Cells.Should().BeLessThan(near.Cells);
        far.Cells.Should().BeGreaterThanOrEqualTo(WakeFoam.FewestCells);
        WakeFoam.Of(in mark, 100f, 10.01f + BoatWake.Seconds, still: false).Alpha.Should().Be(0f);

        // Painted, nothing lies on the way the boat went.
        BoatWake wake = new();
        for (int i = 0; i < 40; i++)
        {
            wake.Leave(1UL, s_foot + new Vector2(i * 6f, 0f), Vector2.UnitX, 24f, 10f);
        }

        using HeadlessGeometry geometry = new(Pixel);
        BoatWakePainter.Draw(geometry.Batch, wake, FlatGround.Water(reach: 24), 10.1f, still: false);
        float[] offsets = [.. geometry.Vertices.ToArray().Select(v => v.Position.Y - s_foot.Y)];
        offsets.Should().Contain(y => y > 0f).And.Contain(y => y < 0f);
        offsets.Should().OnlyContain(y => MathF.Abs(y) > 3f);
    }

    [Fact]
    public void No_pool_of_moonlight_lies_on_water()
    {
        List<PointLight> lights = [];
        new MoonPools().Collect(lights, 0f, new Vector2(-600f), new Vector2(600f), 0.3f, FlatGround.Water());
        lights.Should().BeEmpty();

        new MoonPools().Collect(lights, 0f, new Vector2(-600f), new Vector2(600f), 0.3f, FlatGround.Plain());
        lights.Should().NotBeEmpty();
        MoonPools.Takes(FlatGround.Water(reach: 8), Vector2.Zero, 100f).Should().BeFalse();
    }

    [Fact]
    public void Reduced_motion_holds_rings_and_bubbles_still()
    {
        Span<BodyRing> rings = stackalloc BodyRing[BodyRings.Most];
        Span<BodyRing> later = stackalloc BodyRing[BodyRings.Most];
        int count = BodyRings.Resolve(1f, 4u, moving: true, still: true, rings);
        BodyRings.Resolve(1.4f, 4u, moving: true, still: true, later).Should().Be(count);
        rings[..count].SequenceEqual(later[..count]).Should().BeTrue();
        rings[0].Alpha.Should().BeLessThan(0.4f, "at half strength");

        Span<Bubble> bubbles = stackalloc Bubble[BreathBubbles.Most];
        Span<Bubble> after = stackalloc Bubble[BreathBubbles.Most];
        int held = BreathBubbles.Resolve(1f, 4u, still: true, bubbles);
        BreathBubbles.Resolve(1.7f, 4u, still: true, after).Should().Be(held);
        held.Should().BeGreaterThan(0);
        bubbles[..held].SequenceEqual(after[..held]).Should().BeTrue();

        WaterGlint.Of(2, 3, FlatGround.Tile, 1f, still: true).Should().Be(WaterGlint.Of(2, 3, FlatGround.Tile, 5f, still: true));
    }

    [Fact]
    public void Reduced_flashes_and_low_leave_no_glint_on_the_water()
    {
        ChunkWorld2D world = FlatGround.Water();
        WaterView swimming = new(SwimState.Swimming, WaterDepthTier.Medium, 0.3f, 30f, 30f);
        using HeadlessGeometry geometry = new(Pixel);

        foreach (WaterFeel feel in (WaterFeel[])[new(NoFlashes: true), new(Plain: true)])
        {
            SurfaceLightPainter.Glints(geometry.Batch, in swimming, world, in s_view, ColorRgba.White, 1f, feel);
            SurfaceLightPainter.Moon(geometry.Batch, in swimming, world, in s_view, s_foot, 1f, 1f, feel);
        }

        geometry.VertexCount.Should().Be(0);
        SurfaceLightPainter.Glints(geometry.Batch, in swimming, world, in s_view, ColorRgba.White, 1f, default);
        SurfaceLightPainter.Moon(geometry.Batch, in swimming, world, in s_view, s_foot, 1f, 1f, default);
        geometry.VertexCount.Should().BeGreaterThan(0).And.BeLessThanOrEqualTo(1500);
    }

    [Fact]
    public void A_dry_body_takes_no_room_in_the_batch()
    {
        using HeadlessGeometry geometry = new(Pixel);
        // Rectangles until the batch is all but full: it holds 32768 vertices.
        for (int i = 0; i < 8184; i++)
        {
            geometry.Batch.FillRectangle(new RectangleF(0f, 0f, 1f, 1f), s_body);
        }

        int drawn = geometry.VertexCount;
        _ = WadingRenderer.BeginBody(geometry.Batch, tinted: false);
        geometry.VertexCount.Should().Be(drawn, "nothing is flushed for a body on dry land");

        int mark = WadingRenderer.BeginBody(geometry.Batch, tinted: true);
        mark.Should().Be(0, "a rig that may not fit starts a draw call of its own, in one piece");
    }

    [Fact]
    public void A_diver_takes_the_colour_of_their_depth()
    {
        WadingRenderer.Wade high = WadingRenderer.Resolve(FlatGround.Water(WaterDepth.DeepFrom + 0.01f, reach: 4), Vector2.Zero, 35f, 10f);
        WadingRenderer.Wade low = WadingRenderer.Resolve(FlatGround.Water(WaterDepth.MaxDepth, reach: 4), Vector2.Zero, 35f, 10f);

        high.State.Should().Be(SwimState.Diving);
        low.Down.Should().BeGreaterThan(high.Down);
        ColorRgba top = WaterTint.At(null, Vector2.Zero, FlatGround.Tile, high.Depth, high.Down);
        ColorRgba floor = WaterTint.At(null, Vector2.Zero, FlatGround.Tile, low.Depth, low.Down);
        (floor.R + floor.G + floor.B).Should().BeLessThanOrEqualTo(top.R + top.G + top.B);
    }

    [Theory]
    [InlineData(Direction8.West, -1)]
    [InlineData(Direction8.East, 1)]
    public void A_diver_at_rest_breathes_from_the_side_they_face(Direction8 facing, int side)
    {
        using HeadlessGeometry geometry = new(Pixel);
        WadingRenderer.Wade wade = new(1f, 19f, 10f, SwimState.Diving);

        WadingRenderer.DrawFront(geometry.Batch, geometry.Batch.BeginVeil(), art: null, FlatGround.Tile, s_foot, in wade, Vector2.Zero, facing, 0.2f, 1u, default);

        float mean = geometry.Vertices.ToArray().Average(v => v.Position.X - s_foot.X);
        (mean * side).Should().BeGreaterThan(1f);
    }

    [Fact]
    public void No_run_of_a_glint_lies_on_the_sand()
    {
        ChunkWorld2D world = FlatGround.Water(reach: 24);
        MapTile sand = new(BiomeKind.LushPlains, 0.6f, 0.5f, 0.5f, false, 0);
        for (int y = -24; y <= 24; y++)
        {
            for (int x = 8; x <= 24; x++)
            {
                world.LayTile(x, y, in sand);
            }
        }

        WaterView swimming = new(SwimState.Swimming, WaterDepthTier.Medium, 0.05f, 30f, 30f);
        using HeadlessGeometry geometry = new(Pixel);
        for (float time = 0f; time < 20f; time += 0.13f)
        {
            geometry.Batch.End();
            geometry.Batch.Begin();
            SurfaceLightPainter.Glints(geometry.Batch, in swimming, world, in s_view, ColorRgba.White, time, default);
            foreach (VertexColor vertex in geometry.Vertices)
            {
                vertex.Position.X.Should().BeLessThanOrEqualTo((8 * FlatGround.Tile) + Pixel, "a run ends where the water does");
            }
        }
    }

    [Fact]
    public void A_swimmer_allocates_nothing_in_a_frame()
    {
        ChunkWorld2D world = FlatGround.Water(0.5f);
        using GeometryCapture capture = new();
        capture.Batch.MinLineThickness = Pixel;
        WaterView water = new(SwimState.Swimming, WaterDepthTier.Deep, 0.5f, 30f, 30f);
        WadingRenderer.Wade wade = new(1f, 22f, 10f, SwimState.Swimming);
        WadingRenderer.Wade diver = wade with { State = SwimState.Diving };
        float time = 0f;

        AllocationResult result = AllocationProbe.Measure(200, 400, _ =>
        {
            time += 1f / 60f;
            capture.Batch.Begin();
            SurfaceLightPainter.Glints(capture.Batch, in water, world, in s_view, ColorRgba.White, time, default);
            SurfaceLightPainter.Moon(capture.Batch, in water, world, in s_view, s_foot, 1f, time, default);
            WaterView below = water with { SwimState = SwimState.Diving };
            SeaBedPainter.Draw(capture.Batch, in below, world, in s_view, time, default);
            WadingRenderer.DrawBehind(capture.Batch, s_foot, in wade, new Vector2(60f, 0f), time, 1u, default);
            int mark = capture.Batch.BeginVeil();
            capture.Batch.FillTriangle(new Vector2(192f, 180f), new Vector2(208f, 182f), new Vector2(198f, 214f), s_body);
            WadingRenderer.DrawFront(capture.Batch, mark, null, FlatGround.Tile, s_foot, in wade, new Vector2(60f, 0f), Direction8.East, time, 1u, default);
            WadingRenderer.DrawFront(capture.Batch, capture.Batch.BeginVeil(), null, FlatGround.Tile, s_foot, in diver, Vector2.Zero, Direction8.South, time, 2u, default);
            capture.Batch.End();
        });

        result.Bytes.Should().Be(0L, result.ToString());
    }

    // Seconds between two rings being born, from the first ring's spread.
    private static float Born(bool moving)
    {
        Span<BodyRing> rings = stackalloc BodyRing[BodyRings.Most];
        float first = -1f;
        float last = 0f;
        bool had = false;
        for (float time = 0f; time < 12f; time += 0.01f)
        {
            int count = BodyRings.Resolve(time, 0u, moving, still: false, rings);
            bool newborn = count > 0 && rings[0].Spread < 0.03f;
            if (newborn && !had)
            {
                if (first >= 0f)
                {
                    return time - first;
                }

                first = time;
                last = time;
            }

            had = newborn;
        }

        return last;
    }

    private static bool Inside(Vector2[] triangles, Vector2 point)
    {
        for (int i = 0; i < triangles.Length; i += 3)
        {
            float a = Cross(triangles[i], triangles[i + 1], point);
            float b = Cross(triangles[i + 1], triangles[i + 2], point);
            float c = Cross(triangles[i + 2], triangles[i], point);
            if ((a >= -0.01f && b >= -0.01f && c >= -0.01f) || (a <= 0.01f && b <= 0.01f && c <= 0.01f))
            {
                return true;
            }
        }

        return false;
    }

    private static float Cross(Vector2 a, Vector2 b, Vector2 p) => ((b.X - a.X) * (p.Y - a.Y)) - ((b.Y - a.Y) * (p.X - a.X));
}
