// Copyright (c) 2026 PPN Systems. All rights reserved.

using System.Numerics;
using Carbon.Desktop.VectorArt;
using Carbon.Desktop.VectorArt.Animation;
using Carbon.Desktop.VectorArt.Compiled;
using Carbon.Desktop.VectorArt.Rendering;
using Carbon.Desktop.VectorArt.Rendering.Shapes;
using Carbon.Graphics.Batching.Common;
using Carbon.Graphics.Batching.Vertices;
using FluentAssertions;
using Xunit;

namespace Carbon.Desktop.Tests;

/// <summary>A frame's triangles of each kind of shape: how many corners it costs and where they lie (prompt 322).</summary>
public sealed class ShapeListPainterTests
{
    // Every case is drawn at (100, 200) with one art unit two world units, flat (no shade bands) and without an outline.
    private static readonly Vector2 s_origin = new(100f, 200f);

    [Fact]
    public void Draw_Rect_HasItsFourCorners() =>
        Painted(Shape(VectorShapeKind.Rect, new Vector2(2f, 4f), new Vector2(6f, 8f)), 4,
            (104f, 208f), (116f, 208f), (116f, 224f), (104f, 224f));

    [Fact]
    public void Draw_Ellipse_HasTwelveCornersOnItsOutline() =>
        Painted(Shape(VectorShapeKind.Ellipse, new Vector2(10f, 10f), new Vector2(5f, 3f)), 12,
            (130f, 220f), (120f, 226f), (110f, 220f), (120f, 214f));

    [Fact]
    public void Draw_Polygon_HasItsOwnCorners() =>
        Painted(Shape(VectorShapeKind.Polygon, default, default, points: [new(0f, 0f), new(8f, 0f), new(4f, 6f)]), 3,
            (100f, 200f), (116f, 200f), (108f, 212f));

    [Fact]
    public void Draw_Capsule_IsAStrokeWithARoundEndOnEach() =>
        Painted(Shape(VectorShapeKind.Capsule, new Vector2(2f, 5f), new Vector2(12f, 5f), thickness: 3f), 26,
            (104f, 207f), (104f, 213f), (124f, 207f), (124f, 213f), (101f, 210f), (127f, 210f));

    [Fact]
    public void Draw_Line_IsOneStroke() =>
        Painted(Shape(VectorShapeKind.Line, new Vector2(2f, 5f), new Vector2(12f, 5f), thickness: 3f), 4,
            (104f, 207f), (104f, 213f), (124f, 207f), (124f, 213f));

    [Fact]
    public void Draw_Ring_IsSixteenQuadsBetweenTwoEllipses() =>
        Painted(Shape(VectorShapeKind.Ring, new Vector2(10f, 10f), new Vector2(5f, 5f), thickness: 2f), 64,
            (132f, 220f), (128f, 220f), (108f, 220f), (112f, 220f));

    private static CompiledVectorShape Shape(VectorShapeKind kind, Vector2 p0, Vector2 p1, float thickness = 0f, Vector2[]? points = null) =>
        new(kind, VectorBoneId.Root, VectorFacingFilter.Any, p0, p1, 0f, thickness, new ColorRgba(10, 20, 30), false, default, 0f, points, shade: 0f);

    private static void Painted(CompiledVectorShape shape, int corners, params (float X, float Y)[] expected)
    {
        using HeadlessGeometry geometry = new();

        ShapeListPainter.Draw(geometry.Batch, [shape], s_origin, 2f, 2f);

        VertexColor[] vertices = geometry.Vertices.ToArray();
        vertices.Should().HaveCount(corners);
        foreach ((float x, float y) in expected)
        {
            vertices.Should().Contain(v => Vector2.Distance(v.Position, new Vector2(x, y)) <= 0.001f);
        }
    }
}
