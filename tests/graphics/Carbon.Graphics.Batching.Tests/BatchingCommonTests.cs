// Copyright (c) 2026 PPN Systems. All rights reserved.

using System.Numerics;
using System.Runtime.InteropServices;
using Carbon.Graphics.Batching.Common;
using Carbon.Graphics.Batching.Sprites;
using Carbon.Graphics.Batching.Vertices;
using FluentAssertions;
using Xunit;

namespace Carbon.Graphics.Batching.Tests;

public sealed class BatchingCommonTests
{
    [Fact]
    public void ColorRgba_PackedValue_MatchesLittleEndianRgbaLayout()
    {
        // Arrange
        ColorRgba color = new(0x12, 0x34, 0x56, 0x78);

        // Act & Assert
        // 0x78563412
        color.PackedValue.Should().Be(0x78563412);
    }

    [Fact]
    public void ColorRgba_MultiplyOperator_ModulatesComponentWise()
    {
        // Arrange
        ColorRgba white = ColorRgba.White;
        ColorRgba halfRed = new(128, 0, 0, 255);

        // Act
        ColorRgba result = white * halfRed;

        // Assert
        result.R.Should().Be(128);
        result.G.Should().Be(0);
        result.B.Should().Be(0);
        result.A.Should().Be(255);
    }

    [Fact]
    public void RectangleF_Intersects_WhenOverlapping_ReturnsTrue()
    {
        // Arrange
        RectangleF a = new(0f, 0f, 100f, 100f);
        RectangleF b = new(50f, 50f, 100f, 100f);
        RectangleF c = new(200f, 200f, 10f, 10f);

        // Act & Assert
        a.Intersects(b).Should().BeTrue();
        a.Intersects(c).Should().BeFalse();
    }

    [Fact]
    public void SpriteSortKey_Calculate_ForImmediate_ReturnsZeroWithoutThrowing()
    {
        // Act
        float key = SpriteSortKey.Calculate(DepthSortMode.Immediate, footY: 150f, layer: 2, depth: 0.5f, textureHandle: 10);

        // Assert
        key.Should().Be(0f);
    }

    [Fact]
    public void SpriteSortKey_Calculate_ForYSorted_OrdersByLayerThenFootY()
    {
        // Act
        float lowerY = SpriteSortKey.Calculate(DepthSortMode.YSorted, footY: 100f, layer: 0, depth: 0f, textureHandle: 1);
        float higherY = SpriteSortKey.Calculate(DepthSortMode.YSorted, footY: 200f, layer: 0, depth: 0f, textureHandle: 1);
        float higherLayer = SpriteSortKey.Calculate(DepthSortMode.YSorted, footY: 100f, layer: 1, depth: 0f, textureHandle: 1);

        // Assert
        higherY.Should().BeGreaterThan(lowerY);
        higherLayer.Should().BeGreaterThan(higherY);
    }

    [Fact]
    public void ColorRgba_WithAlphaAndWithAlphaFactor_PreserveRgbAndAdjustAlpha()
    {
        ColorRgba baseColor = new(100, 150, 200, 200);

        ColorRgba explicitAlpha = baseColor.WithAlpha(42);
        explicitAlpha.Should().Be(new ColorRgba(100, 150, 200, 42));

        ColorRgba scaled = baseColor.WithAlphaFactor(0.5f);
        scaled.Should().Be(new ColorRgba(100, 150, 200, 100));

        baseColor.WithAlphaFactor(-1f).A.Should().Be(0);
        baseColor.WithAlphaFactor(2f).A.Should().Be(200);
    }

    [Fact]
    public void Vertex2D_And_VertexColor_Equality_MatchesFieldsAndLayout()
    {
        Marshal.SizeOf<Vertex2D>().Should().Be(24);
        Marshal.SizeOf<VertexColor>().Should().Be(16);

        Vertex2D v1 = new(new Vector3(1f, 2f, 0.5f), 0xFF00FF00, new Vector2(0.25f, 0.75f));
        Vertex2D v2 = new(1f, 2f, 0.5f, 0xFF00FF00, 0.25f, 0.75f);
        Vertex2D v3 = new(1f, 2f, 0.5f, 0xFFFFFFFF, 0.25f, 0.75f);

        v1.Equals(v2).Should().BeTrue();
        v1.Equals((object)v2).Should().BeTrue();
        (v1 == v2).Should().BeTrue();
        (v1 != v3).Should().BeTrue();
        v1.GetHashCode().Should().Be(v2.GetHashCode());

        VertexColor c1 = new(new Vector3(3f, 4f, 0f), 0x11223344);
        VertexColor c2 = new(3f, 4f, 0f, 0x11223344);
        VertexColor c3 = new(3f, 4f, 1f, 0x11223344);

        c1.Equals(c2).Should().BeTrue();
        c1.Equals((object)c2).Should().BeTrue();
        (c1 == c2).Should().BeTrue();
        (c1 != c3).Should().BeTrue();
        c1.GetHashCode().Should().Be(c2.GetHashCode());
    }
}
