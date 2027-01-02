// Copyright (c) 2026 PPN Systems. All rights reserved.

using System.Numerics;
using Carbon.App.VectorArt.Compiled;
using Carbon.App.VectorArt.Compiled.Rigs;
using Carbon.App.VectorArt.Painting;
using Carbon.Graphics.Batching.Common;
using FluentAssertions;
using Xunit;

namespace Carbon.Desktop.Tests;

/// <summary>The edge of a thing in the dark is its body in one colour, and a glow is no part of the body.</summary>
public sealed class DeepRimColouringTests
{
    private static readonly ColorRgba s_rim = new(180, 190, 200, 208);

    [Theory]
    [InlineData(255, true)]
    [InlineData(90, false)]
    public void Of_ShouldGiveTheRimToSolidShapesOnly(byte alpha, bool solid)
    {
        CompiledVectorShape shape = new(
            VectorShapeKind.Ellipse, VectorBoneId.Root, VectorFacingFilter.Any, Vector2.Zero, new Vector2(8f), 0f, 0f,
            new ColorRgba(40, 50, 60, alpha), false, default, 0f, null);
        ShapeColouring colouring = new(0f, byte.MaxValue) { Flat = s_rim };

        ShapeInk ink = colouring.Of(in shape);

        ink.Fill.Should().Be(solid ? s_rim : default);
    }
}
