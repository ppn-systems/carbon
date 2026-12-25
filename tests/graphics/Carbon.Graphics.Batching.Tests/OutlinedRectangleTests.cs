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

/// <summary>An outlined rectangle is one ring around its edge: full corners, and no pixel painted twice.</summary>
public sealed class OutlinedRectangleTests
{
    [Theory]
    [InlineData(2f, 0f, 2f)]
    [InlineData(4f, 0f, 4f)]
    [InlineData(1f, 6f, 6f)] // Widened to the minimum line thickness.
    public void DrawRectangle_CoversTheRingAroundTheEdgeExactlyOnce(float thickness, float minimum, float drawn)
    {
        RectangleF rect = new(10f, 20f, 30f, 16f);
        float half = drawn * 0.5f;
        IReadOnlyList<FrameGl.Vertex> triangles = Outline(rect, thickness, minimum);

        // Sample pixel centres that lie on no triangle edge.
        for (float y = 10.25f; y < 48f; y += 0.5f)
        {
            for (float x = 0.13f; x < 52f; x += 0.5f)
            {
                bool outside = x < rect.Left - half || x > rect.Right + half || y < rect.Top - half || y > rect.Bottom + half;
                bool inside = x > rect.Left + half && x < rect.Right - half && y > rect.Top + half && y < rect.Bottom - half;

                Covering(triangles, x, y).Should().Be(outside || inside ? 0 : 1, "the point ({0}, {1}) of a {2} wide outline", x, y, drawn);
            }
        }
    }

    [Fact]
    public void DrawRectangle_IsEightVerticesAndEightTriangles()
    {
        IReadOnlyList<FrameGl.Vertex> triangles = Outline(new RectangleF(10f, 20f, 30f, 16f), 2f, 0f);

        triangles.Should().HaveCount(24);
        triangles.Distinct().Should().HaveCount(8);
    }

    private static IReadOnlyList<FrameGl.Vertex> Outline(in RectangleF rect, float thickness, float minimum)
    {
        (FrameGl frame, GL gl) = FrameGl.Create();
        using GraphicsDevice device = new(gl);
        using GeometryBatch batch = new(device) { MinLineThickness = minimum };

        batch.Begin();
        batch.DrawRectangle(rect, ColorRgba.Red, thickness);
        batch.End();
        return frame.Draws.Single().Vertices;
    }

    private static int Covering(IReadOnlyList<FrameGl.Vertex> triangles, float x, float y)
    {
        int count = 0;
        for (int i = 0; i < triangles.Count; i += 3)
        {
            FrameGl.Vertex a = triangles[i];
            FrameGl.Vertex b = triangles[i + 1];
            FrameGl.Vertex c = triangles[i + 2];
            float ab = Side(a, b, x, y);
            float bc = Side(b, c, x, y);
            float ca = Side(c, a, x, y);
            if ((ab > 0f && bc > 0f && ca > 0f) || (ab < 0f && bc < 0f && ca < 0f))
            {
                count++;
            }
        }

        return count;
    }

    private static float Side(FrameGl.Vertex from, FrameGl.Vertex to, float x, float y) =>
        ((to.X - from.X) * (y - from.Y)) - ((to.Y - from.Y) * (x - from.X));
}
