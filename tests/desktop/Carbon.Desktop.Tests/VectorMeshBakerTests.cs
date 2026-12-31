// Copyright (c) 2026 PPN Systems. All rights reserved.

using System.Linq;
using System.Numerics;
using Carbon.Desktop.VectorArt;
using Carbon.Desktop.VectorArt.Animation;
using Carbon.Desktop.VectorArt.Compiled;
using Carbon.Desktop.VectorArt.Rendering;
using Carbon.Graphics.Batching.Common;
using Carbon.Graphics.Batching.Procedural;
using FluentAssertions;
using Xunit;

namespace Carbon.Desktop.Tests;

/// <summary>The ground's mesh of a shape: how many corners it costs and where they lie, on a tile and over a footprint.</summary>
public sealed class VectorMeshBakerTests
{
    // A tile of 64 world units: one art unit is two world units.
    private const float TileSize = 64f;

    private static readonly CompiledVectorShape s_rect = Shape(VectorShapeKind.Rect, new Vector2(2f, 4f), new Vector2(6f, 8f), 0f);

    [Fact]
    public void StampTileShapes_UprightRect_CostsFourCorners()
    {
        ChunkMeshBuilder builder = new();

        VectorMeshBaker.StampTileShapes(builder, [s_rect], 100f, 200f, TileSize);

        Corners(builder, (104f, 208f), (116f, 208f), (116f, 224f), (104f, 224f));
    }

    [Fact]
    public void StampTileShapes_MirroredUprightRect_LiesAcrossTheTile()
    {
        ChunkMeshBuilder builder = new();

        VectorMeshBaker.StampTileShapes(builder, [s_rect], 100f, 200f, TileSize, mirrorX: true);

        Corners(builder, (148f, 208f), (160f, 208f), (160f, 224f), (148f, 224f));
    }

    [Fact]
    public void StampFootprintShapes_UprightRectTurnedOnce_CostsFourCorners()
    {
        ChunkMeshBuilder builder = new();

        // One clockwise turn of a one by one footprint puts (x, y) at (32 - y, x).
        VectorMeshBaker.StampFootprintShapes(builder, [s_rect], 100f, 200f, TileSize, tilesWide: 1, tilesHigh: 1, turns: 1);

        Corners(builder, (140f, 204f), (156f, 204f), (156f, 216f), (140f, 216f));
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void StampTileShapes_TurnedRect_CostsSixCorners(bool mirrored)
    {
        ChunkMeshBuilder builder = new();

        VectorMeshBaker.StampTileShapes(builder, [Shape(VectorShapeKind.Rect, new Vector2(2f, 4f), new Vector2(6f, 8f), 0.4f)], 0f, 0f, TileSize, mirrored);

        builder.VertexCount.Should().Be(6);
    }

    [Fact]
    public void StampFootprintShapes_Ellipse_CostsAsManyCornersAsOnATile()
    {
        CompiledVectorShape ellipse = Shape(VectorShapeKind.Ellipse, new Vector2(16f, 16f), new Vector2(5f, 3f), 0.3f);
        ChunkMeshBuilder tile = new();
        ChunkMeshBuilder footprint = new();

        VectorMeshBaker.StampTileShapes(tile, [ellipse], 0f, 0f, TileSize);
        VectorMeshBaker.StampFootprintShapes(footprint, [ellipse], 0f, 0f, TileSize, tilesWide: 1, tilesHigh: 1, turns: 0);

        footprint.VertexCount.Should().Be(30).And.Be(tile.VertexCount);
    }

    private static CompiledVectorShape Shape(VectorShapeKind kind, Vector2 p0, Vector2 p1, float radians) =>
        new(kind, VectorBoneId.Root, VectorFacingFilter.Any, p0, p1, radians, 0f, new ColorRgba(10, 20, 30), false, default, 0f, null);

    private static void Corners(ChunkMeshBuilder builder, params (float X, float Y)[] expected)
    {
        Vector2[] corners = [.. builder.Vertices.ToArray().Select(v => v.Position)];

        corners.Should().HaveCount(expected.Length);
        foreach ((float x, float y) in expected)
        {
            corners.Should().Contain(c => Vector2.Distance(c, new Vector2(x, y)) <= 0.001f);
        }
    }
}
