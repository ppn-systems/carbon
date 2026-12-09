// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Linq;
using System.Numerics;
using Carbon.Graphics.Batching.Common;
using Carbon.Graphics.Batching.Geometry;
using Carbon.Graphics.Batching.Vertices;
using FluentAssertions;
using Xunit;

namespace Carbon.Graphics.Batching.Tests;

/// <summary>
/// Covers the band geometry that <see cref="GeometryBatch.FillConvexPolygonBanded"/> fills. Colour assignment lives in
/// GeometryBatch and needs a live GL context, so these tests assert the slice geometry each colour is applied to.
/// </summary>
public sealed class ConvexBandClipperTests
{
    private static readonly Vector2[] s_unitSquare =
    [
        new(0f, 0f),
        new(10f, 0f),
        new(10f, 10f),
        new(0f, 10f),
    ];

    [Fact]
    public void FillConvexPolygonBanded_Square_ProducesThreeSlicesWithExpectedColors()
    {
        // Arrange: a 10x10 square, top = Y 0 (screen space), bottom = Y 10. Light takes the top 30%, dark the bottom 25%.
        // Distinct pure colours so a swapped light/dark mapping would fail the assertions below.
        ColorRgba light = new(255, 0, 0, 255);
        ColorRgba mid = new(0, 255, 0, 255);
        ColorRgba dark = new(0, 0, 255, 255);
        VertexColor[] vertices = new VertexColor[64];
        ushort[] indices = new ushort[64];
        int vertexCount = 0;
        int indexCount = 0;

        // Act: the same call GeometryBatch.FillConvexPolygonBanded makes.
        ConvexBandClipper.AppendBands(s_unitSquare, light, mid, dark, 0.30f, 0.25f, 0f, vertices, ref vertexCount, indices, ref indexCount);

        // Assert: every vertex carries one of the three band colours, and its Y lies inside that colour's band.
        VertexColor[] written = vertices[..vertexCount];
        written.Should().OnlyContain(v => v.Color == light.PackedValue || v.Color == mid.PackedValue || v.Color == dark.PackedValue);

        VertexColor[] lightVerts = [.. written.Where(v => v.Color == light.PackedValue)];
        VertexColor[] midVerts = [.. written.Where(v => v.Color == mid.PackedValue)];
        VertexColor[] darkVerts = [.. written.Where(v => v.Color == dark.PackedValue)];

        lightVerts.Should().NotBeEmpty();
        midVerts.Should().NotBeEmpty();
        darkVerts.Should().NotBeEmpty();
        lightVerts.Should().OnlyContain(v => v.Position.Y <= 3f + 1e-4f);
        midVerts.Should().OnlyContain(v => v.Position.Y >= 3f - 1e-4f && v.Position.Y <= 7.5f + 1e-4f);
        darkVerts.Should().OnlyContain(v => v.Position.Y >= 7.5f - 1e-4f);

        // Each band is a triangle fan of its own vertices, so every index stays inside the vertices written.
        indices[..indexCount].Should().OnlyContain(i => i < vertexCount);
    }

    [Fact]
    public void FillConvexPolygonBanded_SliceAreasSumToPolygonArea()
    {
        // Arrange: a non-square convex hexagon-ish quad so the cut lines cross both edges.
        Vector2[] polygon =
        [
            new(2f, 0f),
            new(14f, 3f),
            new(12f, 11f),
            new(0f, 9f),
            new(-1f, 4f),
        ];
        Span<Vector2> light = stackalloc Vector2[ConvexBandClipper.MaxOutputVertices];
        Span<Vector2> mid = stackalloc Vector2[ConvexBandClipper.MaxOutputVertices];
        Span<Vector2> dark = stackalloc Vector2[ConvexBandClipper.MaxOutputVertices];

        // Act
        ConvexBandClipper.Split(polygon, 0.30f, 0.25f, light, mid, dark, out int lightCount, out int midCount, out int darkCount);

        // Assert
        float total = Area(polygon);
        float sliceSum = Area(light[..lightCount]) + Area(mid[..midCount]) + Area(dark[..darkCount]);
        sliceSum.Should().BeApproximately(total, total * 1e-4f);
    }

    /// <summary>Shoelace area of a simple polygon (absolute value).</summary>
    private static float Area(ReadOnlySpan<Vector2> poly)
    {
        if (poly.Length < 3)
        {
            return 0f;
        }

        float sum = 0f;
        for (int i = 0; i < poly.Length; i++)
        {
            Vector2 a = poly[i];
            Vector2 b = poly[(i + 1) % poly.Length];
            sum += (a.X * b.Y) - (b.X * a.Y);
        }

        return MathF.Abs(sum) * 0.5f;
    }
}
