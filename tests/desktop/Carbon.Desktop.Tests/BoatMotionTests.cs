// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Collections.Generic;
using System.Numerics;
using Carbon.Desktop.Rendering.World.Boats;
using Carbon.Desktop.VectorArt;
using Carbon.Graphics.Animation.Directions;
using Carbon.Graphics.Batching.Geometry;
using Carbon.Graphics.Batching.Vertices;
using Carbon.Desktop.Tests.Fakes;
using Carbon.Testing;
using Carbon.Maps.Streaming;
using FluentAssertions;
using Xunit;

namespace Carbon.Desktop.Tests;

/// <summary>Prompt 217: the stroke, the sail, the wake and boarding, from the choreography the world uses.</summary>
public sealed class BoatMotionTests
{
    private static readonly ChunkWorld2D s_sea = FlatGround.Water(reach: 64);

    private const float Step = 1f / 60f;

    [Theory]
    [InlineData(60f)]
    [InlineData(230f)]
    public void Stroke_FollowsTheDistance_NotTheSpeed(float speed)
    {
        BoatStage stage = new();
        float time = 10f;
        float travelled = 0f;
        float last = stage.Frame(BoatStage.Boat(BoatStage.Rowing), time).Stroke;
        int strokes = 0;
        while (travelled < (BoatStroke.Length * 6f) + 10f)
        {
            time += Step;
            travelled += speed * Step;
            float phase = stage.Frame(BoatStage.Boat(BoatStage.Rowing), time, velocity: new Vector2(speed, 0f)).Stroke;
            strokes += phase < last - 0.5f ? 1 : 0;
            last = phase;
        }

        strokes.Should().Be(6);
    }

    [Theory]
    [InlineData(0f, 0.5f, 0f)]
    [InlineData(1f, 0f, 0.5f)]
    [InlineData(1f, 1f, 1f)]
    public void Sail_FillsWithSpeedAndGust(float underway, float gust, float picture) =>
        SailFill.Of(underway, gust).Should().Be(picture);

    [Fact]
    public void Sway_BobsAtRest_AndSettlesUnderWay()
    {
        BoatSway.Bob(BoatSway.BobSeconds * 0.5f, 0f).Should().BeApproximately(1f, 0.001f);
        BoatSway.Bob(BoatSway.BobSeconds * 0.5f, 1f).Should().Be(0f);
        BoatSway.Bow(1f, -1f, -1f).Should().Be(1f);
        BoatSway.Bow(0.3f, BoatSway.StartSeconds * 0.5f, -1f).Should().BeGreaterThan(1f);
        BoatSway.Heel(BoatSway.HeelSeconds * 0.5f, 1f).Should().BeApproximately(-1f, 0.001f);
        BoatSway.Heel(BoatSway.HeelSeconds, 1f).Should().Be(0f);
    }

    [Fact]
    public void ReducedMotion_HoldsOnePose_AtAnyTime()
    {
        BoatStage stage = new();
        _ = stage.Frame(BoatStage.Boat(BoatStage.Rowing), 10f, feel: BoatStage.Reduced);

        BoatScene first = stage.Frame(BoatStage.Boat(BoatStage.Rowing), 10.5f, velocity: new Vector2(90f, 0f), feel: BoatStage.Reduced);
        BoatScene later = stage.Frame(BoatStage.Boat(BoatStage.Rowing), 11.7f, velocity: new Vector2(90f, 0f), feel: BoatStage.Reduced);

        later.Hull.Should().Be(first.Hull);
        later.SailorFoot.Should().Be(first.SailorFoot);
        later.Stroke.Should().Be(first.Stroke);
    }

    [Fact]
    public void ReducedMotion_StillLeavesAWake_WhichFadesWhereItIs()
    {
        BoatStage stage = new();
        float time = 10f;
        for (int i = 0; i < 40; i++)
        {
            time += Step;
            _ = stage.Frame(BoatStage.Boat(BoatStage.Sailing), time, velocity: new Vector2(150f, 0f), feel: BoatStage.Reduced, foot: BoatStage.Foot + new Vector2(150f * Step * i, 0f));
        }

        stage.Choreography.Wake.CountAt(stage.Choreography.Wake.SlotOf(BoatStage.Sailor), time).Should().BeGreaterThan(0);
    }

    [Fact]
    public void Low_LeavesNoWake_AndStaysStill()
    {
        BoatStage stage = new();
        float time = 10f;
        BoatScene scene = stage.Frame(BoatStage.Boat(BoatStage.Sailing), time, detailed: false);
        for (int i = 0; i < 90; i++)
        {
            time += Step;
            scene = stage.Frame(BoatStage.Boat(BoatStage.Sailing), time, velocity: new Vector2(150f, 0f), detailed: false, foot: BoatStage.Foot + new Vector2(150f * Step * i, 0f));
        }

        stage.Choreography.Wake.CountAt(stage.Choreography.Wake.SlotOf(BoatStage.Sailor), time).Should().Be(0);
        scene.Stroke.Should().Be(0f);
    }

    [Fact]
    public void WakeMarks_StayWhereTheBoatWas_WhileItTurns_AndAreGoneAfterTheirTime()
    {
        BoatWake wake = new();
        for (int i = 0; i < 4; i++)
        {
            wake.Leave(1UL, new Vector2(i * 10f, 0f), Vector2.UnitX, 12f, 1f);
        }

        Vector2 oldest = wake.MarkAt(wake.SlotOf(1UL), wake.CountAt(wake.SlotOf(1UL), 1f) - 1).Position;
        wake.Leave(1UL, new Vector2(30f, 10f), Vector2.UnitY, 12f, 1.1f);

        wake.MarkAt(wake.SlotOf(1UL), wake.CountAt(wake.SlotOf(1UL), 1.1f) - 1).Position.Should().Be(oldest);
        wake.MarkAt(wake.SlotOf(1UL), 0).Heading.Should().Be(Vector2.UnitY);
        wake.CountAt(wake.SlotOf(1UL), 1f + BoatWake.Seconds).Should().Be(1, "only the mark of the turn is young enough");
        wake.CountAt(wake.SlotOf(1UL), 1.1f + BoatWake.Seconds).Should().Be(0);
    }

    [Fact]
    public void WakeTable_NeverGrows_AndForgetsTheBoatLongestGone()
    {
        BoatWake wake = new();
        for (int i = 0; i < BoatWake.Marks * 3; i++)
        {
            wake.Leave(1UL, new Vector2(i * 10f, 0f), Vector2.UnitX, 12f, 1f);
        }

        wake.CountAt(wake.SlotOf(1UL), 1f).Should().Be(BoatWake.Marks);
        for (ulong boat = 2UL; boat <= BoatWake.Boats + 1; boat++)
        {
            wake.Leave(boat, new Vector2(10f, boat * 40f), Vector2.UnitX, 12f, 1f + (boat * 0.01f));
        }

        wake.CountAt(wake.SlotOf(1UL), 1.1f).Should().Be(0);
        wake.CountAt(wake.SlotOf(BoatWake.Boats + 1), 1.1f).Should().Be(1);
    }

    [Fact]
    public void TheWake_OutlivesTheBoarding_ItBelongsToTheWater()
    {
        BoatStage stage = new();
        float time = 10f;
        for (int i = 0; i < 40; i++)
        {
            time += Step;
            _ = stage.Frame(BoatStage.Boat(BoatStage.Sailing), time, velocity: new Vector2(150f, 0f), foot: BoatStage.Foot + new Vector2(150f * Step * i, 0f));
        }

        // Stepped off, past the whole boarding, with the youngest marks not half gone.
        _ = stage.Frame(null, time + Step);
        _ = stage.Frame(null, time + 0.1f);
        _ = stage.Frame(null, time + 0.45f);

        using HeadlessGeometry water = new(1.5f);
        BoatWakePainter.Draw(water.Batch, stage.Choreography.Wake, s_sea, time + 0.45f, false);

        water.VertexCount.Should().BeGreaterThan(0);
    }

    [Fact]
    public void AFullWakeTable_TurnsAwayAFartherBoat_AndGivesANearerOneTheFarthestPlace()
    {
        BoatWake wake = new();
        for (ulong boat = 1UL; boat <= BoatWake.Boats; boat++)
        {
            wake.Leave(boat, new Vector2(boat * 40f, 0f), Vector2.UnitX, 12f, 1f);
        }

        wake.Leave(100UL, new Vector2(4000f, 0f), Vector2.UnitX, 12f, 1.1f);

        wake.CountAt(wake.SlotOf(100UL), 1.1f).Should().Be(0, "it is farther than every boat in the table");
        wake.CountAt(wake.SlotOf(1UL), 1.1f).Should().Be(1);

        wake.Leave(101UL, new Vector2(10f, 0f), Vector2.UnitX, 12f, 1.2f);

        wake.CountAt(wake.SlotOf(101UL), 1.2f).Should().Be(1);
        wake.CountAt(wake.SlotOf(BoatWake.Boats), 1.2f).Should().Be(0, "the farthest boat made room");
        wake.CountAt(wake.SlotOf(1UL), 1.2f).Should().Be(1);
    }

    [Fact]
    public void Boarding_LiftsTheHullAndHopsTheSailor_AndSteppingOffRunsBack()
    {
        BoatBoarding start = BoatBoarding.Of(0f, leaving: false, reduceMotion: false);
        BoatBoarding middle = BoatBoarding.Of(BoatBoarding.Seconds * 0.5f, leaving: false, reduceMotion: false);
        BoatBoarding off = BoatBoarding.Of(0f, leaving: true, reduceMotion: false);
        BoatBoarding reduced = BoatBoarding.Of(BoatBoarding.ReducedSeconds * 0.5f, leaving: false, reduceMotion: true);

        start.Rise.Should().Be(0f);
        middle.Hop.Should().BeGreaterThan(4f);
        off.Rise.Should().Be(1f);
        reduced.Hop.Should().Be(0f);
        reduced.Rise.Should().BeApproximately(0.5f, 0.001f);

        BoatStage stage = new();
        _ = stage.Frame(null, 10f);
        _ = stage.Frame(BoatStage.Boat(BoatStage.Sailing), 10.01f);
        BoatScene hopping = stage.Frame(BoatStage.Boat(BoatStage.Sailing), 10.01f + (BoatBoarding.Seconds * 0.5f));
        BoatScene settled = stage.Frame(BoatStage.Boat(BoatStage.Sailing), 12f);

        hopping.SailorFoot.Y.Should().BeLessThan(MathF.Min(BoatStage.Foot.Y, settled.SailorFoot.Y) - 4f, "the sailor hops in");
    }

    [Theory]
    [InlineData(Direction8.North, true)]
    [InlineData(Direction8.South, false)]
    public void MastSide_DecidesTheOrder(Direction8 direction, bool sailBehind)
    {
        CompiledRideArt boat = BoatStage.Boat(BoatStage.Sailing);
        using GeometryCapture capture = new();
        BoatScene scene = new BoatStage().Frame(boat, 10f, direction);

        float behind = Top(capture, batch => BoatPresenter.DrawBehind(batch, in scene, s_sea));
        float front = Top(capture, batch => BoatPresenter.DrawFront(batch, in scene, s_sea));

        float mastHeight = 55f;
        (sailBehind ? behind : front).Should().BeLessThan(scene.Hull.Y - mastHeight, "the mast is drawn there");
        (sailBehind ? front : behind).Should().BeGreaterThan(scene.Hull.Y - mastHeight);
    }

    [Theory]
    [InlineData(BoatStage.Rowing)]
    [InlineData(BoatStage.Sailing)]
    public void NothingBeforeTheSailor_CoversTheirHead(uint item)
    {
        CompiledRideArt boat = BoatStage.Boat(item);
        using GeometryCapture capture = new();
        foreach (Direction8 direction in (Direction8[])[Direction8.East, Direction8.West, Direction8.South, Direction8.North])
        {
            BoatScene scene = new BoatStage().Frame(boat, 10f, direction);

            // The head of a standing hero: 14 wide, from the crown down to the chin.
            Vector2 min = scene.SailorFoot + new Vector2(-6f, -34f);
            Vector2 max = scene.SailorFoot + new Vector2(6f, -24f);
            (IReadOnlyList<VertexColor> drawn, IReadOnlyList<ushort> indices) = capture.Triangles(batch => BoatPresenter.DrawFront(batch, in scene, s_sea));

            Covers(drawn, indices, min, max).Should().BeFalse($"facing {direction}");
        }
    }

    [Fact]
    public void TenBoats_AllocateNothingPerFrame()
    {
        BoatStage stage = new();
        using GeometryCapture capture = new();
        CompiledRideArt[] boats = [BoatStage.Boat(BoatStage.Rowing), BoatStage.Boat(BoatStage.Sailing)];
        capture.Batch.MinLineThickness = 1.5f;
        float time = 10f;

        AllocationResult result = AllocationProbe.Measure(200, 400, i =>
        {
            time += Step;
            capture.Batch.Begin();
            for (int boat = 0; boat < 10; boat++)
            {
                Vector2 foot = new((boat * 80f) + (time * 90f), 200f);
                BoatSailor sailor = new((ulong)boat + 1UL, boats[boat % 2], foot, Direction8.East, new Vector2(90f, 0f));
                BoatScene scene = stage.Choreography.Prepare(in sailor, BoatStage.Full, true, time);
                BoatWakePainter.Draw(capture.Batch, stage.Choreography.Wake, s_sea, time, false);
                BoatPresenter.DrawBehind(capture.Batch, in scene, s_sea);
                BoatPresenter.DrawFront(capture.Batch, in scene, s_sea);
            }

            capture.Batch.End();
        });

        result.Bytes.Should().Be(0);
    }

    // The highest point drawn: the smallest y.
    private static float Top(GeometryCapture capture, Action<GeometryBatch> draw)
    {
        float top = float.MaxValue;
        foreach (VertexColor vertex in capture.Draw(draw))
        {
            top = MathF.Min(top, vertex.Position.Y);
        }

        return top;
    }

    // Whether any triangle's bounds reach into the rectangle.
    private static bool Covers(IReadOnlyList<VertexColor> vertices, IReadOnlyList<ushort> indices, Vector2 min, Vector2 max)
    {
        for (int i = 0; i + 2 < indices.Count; i += 3)
        {
            Vector2 a = Position(vertices[indices[i]]);
            Vector2 b = Position(vertices[indices[i + 1]]);
            Vector2 c = Position(vertices[indices[i + 2]]);
            Vector2 low = Vector2.Min(a, Vector2.Min(b, c));
            Vector2 high = Vector2.Max(a, Vector2.Max(b, c));
            if (low.X < max.X && high.X > min.X && low.Y < max.Y && high.Y > min.Y)
            {
                return true;
            }
        }

        return false;
    }

    private static Vector2 Position(VertexColor vertex) => new(vertex.Position.X, vertex.Position.Y);
}
