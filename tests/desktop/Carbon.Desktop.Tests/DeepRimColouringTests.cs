// Copyright (c) 2026 PPN Systems. All rights reserved.

using System.Numerics;
using Carbon.App.VectorArt.Compiled;
using Carbon.App.VectorArt.Compiled.Rigs;
using Carbon.App.VectorArt.Rendering.Props;
using Carbon.Graphics.Batching.Common;
using FluentAssertions;
using Xunit;

namespace Carbon.Desktop.Tests;

/// <summary>The edge of a thing in the dark is a few rectangles round its body, and a glow is no part of the body.</summary>
public sealed class DeepRimColouringTests
{
    [Fact]
    public void Of_ShouldTraceASolidBodyInFewRectanglesOutsideIt()
    {
        CompiledVectorShape[] edge = new PropRimShapes().Of([Square(alpha: 255)], 0);

        edge.Should().HaveCount(3, "a square has a head and two sides");
        foreach (CompiledVectorShape piece in edge)
        {
            Vector2 middle = piece.P0 + (piece.P1 * 0.5f);
            bool within = middle.X is > 0f and < 12f && middle.Y is > 0f and < 12f;
            within.Should().BeFalse("the edge lies just outside the body");
        }
    }

    [Fact]
    public void Of_ShouldGiveAGlowNoEdge() => new PropRimShapes().Of([Square(alpha: 90)], 0).Should().BeEmpty();

    private static CompiledVectorShape Square(byte alpha) => new(
        VectorShapeKind.Rect, VectorBoneId.Root, VectorFacingFilter.Any, Vector2.Zero, new Vector2(12f), 0f, 0f,
        new ColorRgba(40, 50, 60, alpha), false, default, 0f, null);
}
