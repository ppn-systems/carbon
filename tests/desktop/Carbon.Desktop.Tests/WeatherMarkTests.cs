// Copyright (c) 2026 PPN Systems. All rights reserved.

using System.Numerics;
using Carbon.Desktop.Rendering.World.Weathering;
using Carbon.Desktop.VectorArt;
using Carbon.Desktop.VectorArt.Animation;
using Carbon.Desktop.VectorArt.Rendering;
using Carbon.Graphics.Batching.Common;
using FluentAssertions;
using Xunit;

namespace Carbon.Desktop.Tests;

/// <summary>Drips, prints, breath and the edge snow lies on (prompt 304 D8, D9, D10, D11).</summary>
public sealed class WeatherMarkTests
{
    private const float Step = 1f / 30f;

    [Theory]
    [InlineData(DripTimetable.EaveSeconds)]
    [InlineData(DripTimetable.CrownSeconds)]
    public void Eaves_drip_after_the_rain_and_then_stop(float driesIn)
    {
        int raining = Drops(sinceRain: 0f, driesIn);
        int drying = Drops(sinceRain: driesIn * 0.8f, driesIn);

        raining.Should().BeInRange(60 * 12 * 10 / 16, (60 * 12 * 10 / 9) + 12, "each of twelve places lets one go every 0.9 to 1.6 s");
        drying.Should().BeInRange(1, raining / 3, "the pauses grow as the roof runs dry");
        Drops(sinceRain: driesIn, driesIn).Should().Be(0);
        Drops(sinceRain: float.PositiveInfinity, driesIn).Should().Be(0);
    }

    [Fact]
    public void Prints_fill_faster_in_snowfall_and_a_teleport_leaves_none()
    {
        PrintTrail still = Walked(across: 140f);
        PrintTrail snowed = Walked(across: 140f);
        still.Count.Should().Be(10, "one every 14 units");

        still.Step([], 9f, snowing: false);
        snowed.Step([], 9f, snowing: true);
        still.Count.Should().Be(10);
        snowed.Count.Should().Be(0);
        still.Step([], 17f, snowing: false);
        still.Count.Should().Be(0);

        PrintTrail jumped = new();
        jumped.Step([Walking(Vector2.Zero)], Step, snowing: false);
        jumped.Step([Walking(new Vector2(49f, 0f))], Step, snowing: false);
        jumped.Count.Should().Be(0);
    }

    [Fact]
    public void Prints_stay_on_one_ring_and_none_come_from_who_is_not_on_foot()
    {
        Walked(across: 14f * (PrintTrail.Most + 20)).Count.Should().Be(PrintTrail.Most);

        PrintTrail riding = new();
        for (int i = 0; i <= 20; i++)
        {
            riding.Step([Walking(new Vector2(i * 7f, 0f)) with { LeavesPrints = false }], Step, snowing: false);
        }

        riding.Count.Should().Be(0);
    }

    [Fact]
    public void Each_mouth_breathes_at_its_own_moment()
    {
        int together = 0;
        int puffing = 0;
        for (float time = 0f; time < 60f; time += 0.1f)
        {
            bool one = BreathPainter.TryGetPuff(time, 1UL, out float age);
            bool two = BreathPainter.TryGetPuff(time, 2UL, out _);
            puffing += one ? 1 : 0;
            together += one && two ? 1 : 0;
            if (one)
            {
                age.Should().BeInRange(0f, BreathPainter.Lasts);
            }
        }

        puffing.Should().BeInRange(600 * 9 / 38, (600 * 9 / 26) + 20);
        together.Should().BeLessThan(puffing);
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public void With_reduced_motion_a_breath_only_fades_where_it_is(bool still)
    {
        float time = 0f;
        while (!BreathPainter.TryGetPuff(time, 1UL, out float age) || age > 0.1f)
        {
            time += 0.02f;
        }

        using HeadlessGeometry geometry = new();
        BreathPainter.Draw(geometry.Batch, [Walking(Vector2.Zero)], time, default, still);
        Vector2 first = geometry.Vertices[0].Position;
        geometry.Clear();
        BreathPainter.Draw(geometry.Batch, [Walking(Vector2.Zero)], time + 0.6f, default, still);

        (geometry.Vertices[0].Position == first).Should().Be(still);
    }

    [Fact]
    public void Snow_lies_on_the_upper_edge_of_a_drawing()
    {
        CompiledVectorShape mound = new(
            VectorShapeKind.Ellipse, VectorBoneId.Root, VectorFacingFilter.Any, Vector2.Zero, new Vector2(12f, 6f), 0f, 0f,
            new ColorRgba(80, 90, 100, 255), false, default, 0f, null);
        CompiledVectorShape shadow = new(
            VectorShapeKind.Ellipse, VectorBoneId.Root, VectorFacingFilter.Any, Vector2.Zero, new Vector2(30f, 30f), 0f, 0f,
            new ColorRgba(0, 0, 0, 40), false, default, 0f, null);

        UpperEdge edge = UpperEdge.Of([shadow, mound]);

        edge.Width.Should().BeApproximately(24f / SnowCaps.Columns, 0.001f);
        edge.Top(2).Should().BeLessThan(edge.Top(0), "the middle of a mound stands higher than its side");
        edge.Top(0).Should().BeApproximately(edge.Top(SnowCaps.Columns - 1), 0.001f);
        edge.Top(2).Should().BeApproximately(-6f, 0.2f, "a faint contact shadow holds no snow");
    }

    private static int Drops(float sinceRain, float driesIn)
    {
        int drops = 0;
        for (uint place = 1; place <= 12; place++)
        {
            bool before = true;
            for (int frame = 0; frame < 60 * 30; frame++)
            {
                bool now = DripTimetable.TryGetDrop(frame * Step, place * 7919u, sinceRain, driesIn, out _);
                drops += now && !before ? 1 : 0;
                before = now;
            }
        }

        return drops;
    }

    private static Walker Walking(Vector2 foot) => new(1UL, foot, foot, Vector2.UnitX, LeavesPrints: true, Breathes: true);

    private static PrintTrail Walked(float across)
    {
        PrintTrail trail = new();
        for (float x = 0f; x <= across; x += 2f)
        {
            trail.Step([Walking(new Vector2(x, 0f))], 0f, snowing: false);
        }

        return trail;
    }
}
