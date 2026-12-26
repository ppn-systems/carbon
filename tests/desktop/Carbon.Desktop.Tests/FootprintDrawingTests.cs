// Copyright (c) 2026 PPN Systems. All rights reserved.

using System.Numerics;
using Carbon.Desktop.Rendering.World.Structures;
using Carbon.Desktop.VectorArt;
using Carbon.Desktop.VectorArt.Animation;
using Carbon.Desktop.VectorArt.Rendering;
using Carbon.Graphics.Batching.Vertices;
using Carbon.Maps.Building.Structures;
using FluentAssertions;
using Xunit;

namespace Carbon.Desktop.Tests;

/// <summary>The ghost and the building site draw a piece of several tiles once, in the facing it will have (prompt 285).</summary>
public sealed class FootprintDrawingTests
{
    private const float Tile = 32f;

    [Fact]
    public void A_ghost_of_a_two_tile_piece_is_drawn_once()
    {
        CompiledStructureArt stall = Stall();
        using HeadlessGeometry once = new();
        BonePose pose = BonePose.Identity;
        foreach (CompiledVectorShape shape in stall.Shapes)
        {
            RigShapePainter.DrawShapeAt(once.Batch, in shape, in pose, new Vector2(3 * Tile, 4 * Tile), 1f, 1f);
        }

        using HeadlessGeometry ghost = Ghost(StructureRotation.North);

        ghost.VertexCount.Should().Be(once.VertexCount);
    }

    [Fact]
    public void A_ghost_of_a_turned_piece_stays_inside_its_turned_footprint()
    {
        using HeadlessGeometry ghost = Ghost(StructureRotation.East);

        foreach (VertexColor vertex in ghost.Vertices)
        {
            vertex.Position.X.Should().BeInRange((3 * Tile) - 2f, (4 * Tile) + 2f);
            vertex.Position.Y.Should().BeInRange((4 * Tile) - 2f, (6 * Tile) + 2f);
        }
    }

    private static HeadlessGeometry Ghost(StructureRotation rotation)
    {
        HeadlessGeometry geometry = new();
        FootprintArt.Draw(geometry.Batch, HeroArt.Library, StructureKind.MarketStall, rotation, StructureCategory.Station, 3, 4, Tile, 255);
        return geometry;
    }

    private static CompiledStructureArt Stall()
    {
        HeroArt.Library.TryGetStructure((byte)StructureKind.MarketStall, out CompiledStructureArt? stall).Should().BeTrue();
        return stall!;
    }
}
