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
            // The roof stands up to 8 units above its footprint.
            vertex.Position.Y.Should().BeInRange((4 * Tile) - 9f, (6 * Tile) + 2f);
        }
    }

    [Fact]
    public void A_stall_facing_east_is_drawn_from_its_own_shapes()
    {
        CompiledStructureArt stall = Stall();

        // The front of a piece rotated to the west looks east.
        StructureDrawing drawing = StructureDrawing.Of(stall, StructureRotation.West, StructureCategory.Station, open: false);

        drawing.Shapes.Should().BeSameAs(stall.EastShapes).And.NotBeEmpty();
        drawing.Should().BeEquivalentTo(new { TilesWide = 1, TilesHigh = 2, Turns = 0 });
    }

    [Theory]
    [InlineData(StructureRotation.North, 2, 1)]
    [InlineData(StructureRotation.East, 1, 2)]
    [InlineData(StructureRotation.South, 2, 1)]
    public void A_stall_is_never_turned_and_takes_the_drawing_of_its_front(StructureRotation rotation, int wide, int high)
    {
        CompiledStructureArt stall = Stall();
        CompiledVectorShape[] front = rotation switch
        {
            StructureRotation.East => stall.WestShapes,
            StructureRotation.South => stall.NorthShapes,
            StructureRotation.North or StructureRotation.West or _ => stall.Shapes,
        };

        StructureDrawing drawing = StructureDrawing.Of(stall, rotation, StructureCategory.Station, open: false);

        drawing.Should().Be(new StructureDrawing(front, wide, high, 0));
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
