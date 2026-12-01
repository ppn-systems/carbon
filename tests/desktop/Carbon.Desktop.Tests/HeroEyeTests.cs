// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Numerics;
using Carbon.Desktop.Rendering.VectorArt.Characters;
using Carbon.Graphics.Batching.Common;
using FluentAssertions;
using Xunit;

namespace Carbon.Desktop.Tests;

/// <summary>
/// #266: a hero eye a few pixels across is drawn as at most three pixel-snapped shapes (white, pupil, one catch-light
/// pixel), picked by on-screen size, so it never reads as speckle and idle and walk frames look the same.
/// </summary>
public sealed class HeroEyeTests
{
    private static readonly ColorRgba s_iris = new(37, 99, 235, 255);

    [Theory]
    [InlineData(1.3f, 1.55f, 1f)] // world scale, one pixel per unit
    [InlineData(1.3f, 1.55f, 0.5f)] // showcase sheet at x2
    [InlineData(1.15f, 1.15f, 1f)] // narrow face style
    [InlineData(1.3f, 1.55f, 3f)] // pixel-art mode, eye under one low-res pixel
    public void HeroEye_SmallScale_DrawsAtMostThreeShapes(float rx, float ry, float pixel)
    {
        Span<EyeShape> shapes = stackalloc EyeShape[ModularCharacterOverlays.MaxEyeShapes];

        int count = ModularCharacterOverlays.BuildEye(shapes, new Vector2(10.3f, -25.7f), rx, ry, 1f, s_iris, 0f, pixel);

        ModularCharacterOverlays.IsSmallEye(rx, ry, pixel).Should().BeTrue();
        count.Should().BeInRange(2, 3, "a small eye is a white, a pupil and at most one catch-light pixel");
        for (int i = 0; i < count; i++)
        {
            shapes[i].Kind.Should().Be(EyeShapeKind.Rect);
            IsWholePixels(shapes[i].A.X, pixel).Should().BeTrue("shape {0} starts on a pixel edge", i);
            IsWholePixels(shapes[i].A.Y, pixel).Should().BeTrue("shape {0} starts on a pixel edge", i);
            IsWholePixels(shapes[i].B.X, pixel).Should().BeTrue("shape {0} is whole pixels wide", i);
            IsWholePixels(shapes[i].B.Y, pixel).Should().BeTrue("shape {0} is whole pixels tall", i);
        }

        if (count == 3)
        {
            shapes[2].B.Should().Be(new Vector2(pixel, pixel), "the catch-light is one pixel");
        }
    }

    [Fact]
    public void HeroEye_SubPixelHeadBob_KeepsTheSameShapes()
    {
        // Idle and walk differ by a sub-pixel head offset; the eye must keep the same shapes and sizes.
        Span<EyeShape> idle = stackalloc EyeShape[ModularCharacterOverlays.MaxEyeShapes];
        Span<EyeShape> walk = stackalloc EyeShape[ModularCharacterOverlays.MaxEyeShapes];

        int idleCount = ModularCharacterOverlays.BuildEye(idle, new Vector2(4.0f, -26.0f), 1.34f, 1.6f, 1f, s_iris, 0f, 0.5f);
        int walkCount = ModularCharacterOverlays.BuildEye(walk, new Vector2(4.1f, -25.8f), 1.34f, 1.6f, 1f, s_iris, 0f, 0.5f);

        walkCount.Should().Be(idleCount);
        for (int i = 0; i < idleCount; i++)
        {
            walk[i].B.Should().Be(idle[i].B, "shape {0} keeps its size", i);
            walk[i].Color.Should().Be(idle[i].Color);
        }
    }

    [Fact]
    public void HeroEye_LargeScale_KeepsFullDetail()
    {
        Span<EyeShape> shapes = stackalloc EyeShape[ModularCharacterOverlays.MaxEyeShapes];

        int count = ModularCharacterOverlays.BuildEye(shapes, Vector2.Zero, 1.3f * 6f, 1.55f * 6f, 1f, s_iris, 0f, 1f);

        count.Should().Be(ModularCharacterOverlays.MaxEyeShapes, "a portrait-sized eye keeps lashes, iris and highlight");
    }

    private static bool IsWholePixels(float value, float pixel) => MathF.Abs((value / pixel) - MathF.Round(value / pixel)) < 1e-3f;
}
