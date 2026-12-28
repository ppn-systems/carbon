// Copyright (c) 2026 PPN Systems. All rights reserved.

using System.Linq;
using System.Numerics;
using Carbon.Contracts.Maps.Building;
using Carbon.Desktop.VectorArt;
using Carbon.Desktop.VectorArt.Compilation;
using Carbon.Graphics.Batching.Common;
using FluentAssertions;
using Xunit;

namespace Carbon.Desktop.Tests;

/// <summary>What a drawing seen up close must keep: its views, and what lies on which side of them.</summary>
public sealed class CloseUpArtTests
{
    private const byte DeadTree = 7;

    private static readonly VectorArtLibrary s_art = VectorArtLibrary.LoadFromDirectory(VectorArtValidator.TryFindArtRootDirectory()!);
    private static readonly ColorRgba s_red = new(0xDC, 0x26, 0x26, 255);
    private static readonly ColorRgba s_redShade = new(0x9F, 0x1D, 0x3C, 255);

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public void A_stalls_side_view_is_its_roof_seen_from_above(bool east)
    {
        s_art.TryGetStructure((byte)StructureKind.MarketStall, out CompiledStructureArt? stall).Should().BeTrue();
        CompiledVectorShape[] side = east ? stall!.EastShapes : stall!.WestShapes;

        (Vector2 Min, Vector2 Max)[] stripes = [.. side
            .Where(shape => shape.Kind == VectorShapeKind.Rect && shape.Color == s_red)
            .Select(Bounds)
            .Where(box => box.Max.X - box.Min.X >= 8f)];

        stripes.Should().HaveCountGreaterThanOrEqualTo(3, "the stripes are on the roof");
        stripes.Should().OnlyContain(box => box.Max.X - box.Min.X > box.Max.Y - box.Min.Y, "they run across it");
        side.Min(shape => Bounds(shape).Min.Y).Should().BeGreaterThanOrEqualTo(-14.5f, "it keeps under the tile to the north");
    }

    [Fact]
    public void A_stalls_valance_hangs_on_the_side_the_stall_is_open_to()
    {
        s_art.TryGetStructure((byte)StructureKind.MarketStall, out CompiledStructureArt? stall).Should().BeTrue();

        float east = Valance(stall!.EastShapes);
        float west = Valance(stall.WestShapes);

        east.Should().BeGreaterThan(16f);
        west.Should().BeLessThan(16f);
    }

    [Fact]
    public void The_crypt_chest_has_a_drawing_of_itself_open()
    {
        s_art.TryGetStructure((byte)StructureKind.CryptChest, out CompiledStructureArt? chest).Should().BeTrue();

        chest!.OpenShapes.Should().NotBeEmpty();
    }

    [Fact]
    public void A_dead_tree_is_one_of_three()
    {
        s_art.TryGetProp(DeadTree, out CompiledPropArt? tree).Should().BeTrue();

        tree!.GroundBodies.Should().HaveCount(3);
    }

    private static float Valance(CompiledVectorShape[] side)
    {
        CompiledVectorShape[] scallops = [.. side.Where(
            shape => shape.Kind == VectorShapeKind.Polygon && (shape.Color == s_red || shape.Color == s_redShade))];
        scallops.Should().NotBeEmpty();
        return scallops.Average(shape => (Bounds(shape).Min.X + Bounds(shape).Max.X) * 0.5f);
    }

    private static (Vector2 Min, Vector2 Max) Bounds(CompiledVectorShape shape)
    {
        Vector2 min = new(float.MaxValue);
        Vector2 max = new(float.MinValue);
        shape.Grow(ref min, ref max);
        return (min, max);
    }
}
