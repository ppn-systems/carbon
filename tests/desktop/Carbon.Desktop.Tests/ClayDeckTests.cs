// Copyright (c) 2026 PPN Systems. All rights reserved.

using System.Collections.Generic;
using System.Linq;
using Carbon.Desktop.Rendering.Atmospherics;
using Carbon.Desktop.Rendering.Camera;
using Carbon.Desktop.Rendering.World.Terrain.Roofs;
using Carbon.Desktop.Tests.Fakes;
using Carbon.Graphics.Batching.Common;
using Carbon.Graphics.Batching.Vertices;
using Carbon.Maps.Building.Structures;
using Carbon.Maps.Generators;
using Carbon.Maps.Streaming;
using FluentAssertions;
using Xunit;

namespace Carbon.Desktop.Tests;

/// <summary>A clay room of any shape is one deck in a parapet.</summary>
public sealed class ClayDeckTests
{
    private const float Tile = 32f;
    private static readonly uint s_ridge = new ColorRgba(232, 196, 140, 255).PackedValue;
    private static readonly uint s_crest = new ColorRgba(240, 208, 156, 255).PackedValue;

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void A_clay_roof_of_any_shape_has_no_ridge(bool irregular)
    {
        IReadOnlyList<VertexColor> vertices = Draw(irregular);

        vertices.Should().NotContain(vertex => vertex.Color == s_ridge);
        vertices.Should().Contain(vertex => vertex.Color == s_crest);
    }

    [Fact]
    public void A_parapet_runs_along_every_edge_of_a_notch()
    {
        IReadOnlyList<VertexColor> vertices = Draw(irregular: true);

        // The house misses its north-west corner: tiles 10..13 by 10..12. Both edges of the notch carry the crest.
        List<RectangleF> crests = [.. Quads(vertices, s_crest)];
        crests.Should().Contain(q => Covers(q, 11.5f * Tile, (13 * Tile) - 3f), "the notch ends the roof from the north");
        crests.Should().Contain(q => Covers(q, (14 * Tile) + 2f, 11.5f * Tile), "and from the west");
        crests.Should().Contain(q => Covers(q, (14 * Tile) + 2f, (13 * Tile) - 3f), "and where the two meet");
    }

    private static bool Covers(RectangleF q, float x, float y) => x >= q.X && x <= q.X + q.Width && y >= q.Y && y <= q.Y + q.Height;

    private static IEnumerable<RectangleF> Quads(IReadOnlyList<VertexColor> vertices, uint color)
    {
        for (int i = 0; i + 3 < vertices.Count; i += 4)
        {
            if (vertices[i].Color != color)
            {
                continue;
            }

            VertexColor[] quad = [vertices[i], vertices[i + 1], vertices[i + 2], vertices[i + 3]];
            float x = quad.Min(v => v.Position.X);
            float y = quad.Min(v => v.Position.Y);
            yield return new RectangleF(x, y, quad.Max(v => v.Position.X) - x, quad.Max(v => v.Position.Y) - y);
        }
    }

    private static IReadOnlyList<VertexColor> Draw(bool irregular)
    {
        ChunkWorld2D world = new(new ProceduralWorldGenerator(1337UL));
        _ = world.Chunks.GetOrCreate(0, 0);
        (int X, int Y)[] corners = irregular
            ? [(14, 10), (19, 10), (19, 17), (10, 17), (10, 13), (14, 13), (14, 10)]
            : [(10, 10), (19, 10), (19, 17), (10, 17), (10, 10)];
        for (int i = 0; i + 1 < corners.Length; i++)
        {
            (int x, int y) = corners[i];
            while ((x, y) != corners[i + 1])
            {
                world.Buildings.ForcePlaceStructure(x, y, StructureKind.SandstoneWall);
                x += System.Math.Sign(corners[i + 1].X - x);
                y += System.Math.Sign(corners[i + 1].Y - y);
            }
        }

        Houses houses = new(Tile, world.Generator);
        houses.Survey.Refresh(world.Buildings, new ViewBounds(0f, 0f, 30f * Tile, 30f * Tile));
        houses.InView.Room(0).IsRectangular.Should().Be(!irregular);
        using GeometryCapture capture = new();
        return [.. capture.Draw(batch => RoofDrawing.DrawAll(houses, batch, world.Buildings, 30f * Tile, 30f * Tile, 1f, 0f, SunShadow.At(10f, 0f)))];
    }
}
