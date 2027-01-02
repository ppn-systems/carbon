// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Collections.Generic;
using System.Linq;
using System.Numerics;
using Carbon.Graphics.Batching.Common;
using Carbon.Graphics.Batching.Geometry;
using Carbon.Graphics.Batching.Tests.Fakes;
using Carbon.Graphics.OpenGL.Device;
using Carbon.Testing;
using FluentAssertions;
using Silk.NET.OpenGL;
using Xunit;

namespace Carbon.Graphics.Batching.Tests;

/// <summary>A cut removes what lies below a curve, of what was drawn since its mark and of nothing else.</summary>
public sealed class CutBelowTests
{
    // Lowest in the middle, higher at both ends (screen space: larger is lower).
    private static readonly Vector2[] s_curve = [new(0f, 10f), new(20f, 16f), new(40f, 10f)];

    [Fact]
    public void CutBelow_KeepsWhatIsAboveTheCurve_AndNothingBelow()
    {
        (FrameGl frame, GL gl) = FrameGl.Create();
        using GraphicsDevice device = new(gl);
        using GeometryBatch batch = new(device);

        batch.Begin();
        batch.FillRectangle(new RectangleF(0f, 20f, 40f, 10f), ColorRgba.White);
        int mark = batch.BeginVeil();
        batch.FillRectangle(new RectangleF(0f, 0f, 40f, 30f), ColorRgba.Red);
        (float left, float right) = batch.CutBelow(mark, s_curve);
        batch.End();

        FrameGl.Draw draw = frame.Draws.Single();
        IReadOnlyList<FrameGl.Vertex> drawn = draw.Vertices;
        List<FrameGl.Vertex> red = [.. drawn.Where(v => v.Color == ColorRgba.Red.PackedValue)];
        red.Should().NotBeEmpty();
        red.Should().OnlyContain(v => v.Y <= CurveAt(v.X) + 0.01f);
        red.Max(v => v.Y).Should().BeApproximately(16f, 0.01f);
        drawn.Where(v => v.Color == ColorRgba.White.PackedValue).Max(v => v.Y).Should().Be(30f);
        Area(red).Should().BeApproximately(520f, 0.5f);
        left.Should().Be(0f);
        right.Should().Be(40f);
    }

    [Fact]
    public void CutBelow_InASteadyFrame_AllocatesNothing()
    {
        (FrameGl _, GL __) = FrameGl.Create();
        using GL gl = HeadlessGl.Create();
        using GraphicsDevice device = new(gl);
        using GeometryBatch batch = new(device);

        AllocationResult frames = AllocationProbe.Measure(200, 50, _ =>
        {
            batch.Begin();
            int mark = batch.BeginVeil();
            batch.FillCircle(new Vector2(20f, 12f), 14f, ColorRgba.Red);
            batch.CutBelow(mark, s_curve);
            batch.End();
        });

        frames.Bytes.Should().Be(0, frames.ToString());
    }

    private static float CurveAt(float x) => x < 20f ? 10f + (x * 0.3f) : 16f - ((x - 20f) * 0.3f);

    private static float Area(IReadOnlyList<FrameGl.Vertex> corners)
    {
        float area = 0f;
        for (int i = 0; i < corners.Count; i += 3)
        {
            Vector2 a = new(corners[i].X, corners[i].Y);
            Vector2 ab = new Vector2(corners[i + 1].X, corners[i + 1].Y) - a;
            Vector2 ac = new Vector2(corners[i + 2].X, corners[i + 2].Y) - a;
            area += MathF.Abs((ab.X * ac.Y) - (ab.Y * ac.X)) * 0.5f;
        }

        return area;
    }
}
