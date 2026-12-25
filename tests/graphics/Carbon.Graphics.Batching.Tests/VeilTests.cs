// Copyright (c) 2026 PPN Systems. All rights reserved.

using System.Collections.Generic;
using System.Linq;
using Carbon.Graphics.Batching.Common;
using Carbon.Graphics.Batching.Geometry;
using Carbon.Graphics.Batching.Tests.Fakes;
using Carbon.Graphics.OpenGL.Device;
using FluentAssertions;
using Silk.NET.OpenGL;
using Xunit;

namespace Carbon.Graphics.Batching.Tests;

/// <summary>A veil cuts and tints what was drawn since its mark, and nothing drawn before it.</summary>
public sealed class VeilTests
{
    [Fact]
    public void EndVeil_CutsAndTintsOnlyWhatFollowsTheMark()
    {
        (FrameGl frame, GL gl) = FrameGl.Create();
        using GraphicsDevice device = new(gl);
        using GeometryBatch batch = new(device);

        batch.Begin();
        batch.DrawRectangle(new RectangleF(0f, 0f, 10f, 40f), ColorRgba.Red, 1f);
        int untouched = 8;
        int mark = batch.BeginVeil();
        batch.FillTriangle(new(0f, 0f), new(10f, 40f), new(0f, 40f), ColorRgba.Red);
        batch.EndVeil(mark, top: 10f, bottom: 30f, ColorRgba.Black, mix: 1f);
        batch.End();

        IReadOnlyList<FrameGl.Vertex> vertices = frame.Draws.Single().Vertices;
        IReadOnlyList<FrameGl.Vertex> before = [.. vertices.Take(vertices.Count - 3)];
        IReadOnlyList<FrameGl.Vertex> veiled = [.. vertices.Skip(vertices.Count - 3)];

        before.Distinct().Should().HaveCount(untouched);
        before.Should().OnlyContain(v => v.Color == ColorRgba.Red.PackedValue);
        before.Max(v => v.Y).Should().BeGreaterThan(30f);
        veiled.Select(v => v.Y).Should().Equal(10f, 30f, 30f);
        veiled.Should().OnlyContain(v => v.Color == ColorRgba.Black.PackedValue);
    }
}
