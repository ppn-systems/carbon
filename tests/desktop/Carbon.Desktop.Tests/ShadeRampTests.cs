// Copyright (c) 2026 PPN Systems. All rights reserved.

using Carbon.Graphics.Batching.Common;
using FluentAssertions;
using Xunit;
using Carbon.Desktop.VectorArt.Rendering;

namespace Carbon.Desktop.Tests;

public sealed class ShadeRampTests
{
    private static int Luma(ColorRgba c) => c.R + c.G + c.B;

    [Fact]
    public void For_MidGrey_TopIsLighterBottomIsDarker()
    {
        // Arrange
        ColorRgba grey = new(128, 128, 128, 255);

        // Act
        (ColorRgba top, ColorRgba bottom) = ShadeRamp.For(grey);

        // Assert
        Luma(top).Should().BeGreaterThan(Luma(grey));
        Luma(bottom).Should().BeLessThan(Luma(grey));
    }

    [Fact]
    public void For_StrengthZero_ReturnsBaseBoth()
    {
        // Arrange
        ColorRgba tint = new(200, 80, 40, 255);

        // Act
        (ColorRgba top, ColorRgba bottom) = ShadeRamp.For(tint, 0f);

        // Assert
        top.Should().Be(tint);
        bottom.Should().Be(tint);
    }

    [Fact]
    public void For_NearBlack_UsesHalfStrength()
    {
        // Arrange: near-black base; half-strength lift should be smaller than the full-strength lift on mid grey.
        ColorRgba nearBlack = new(12, 12, 12, 255);
        ColorRgba midGrey = new(128, 128, 128, 255);

        // Act
        (ColorRgba blackTop, _) = ShadeRamp.For(nearBlack, 1f);
        (ColorRgba greyTop, _) = ShadeRamp.For(midGrey, 1f);
        (ColorRgba fullTop, _) = ShadeRamp.For(nearBlack, 2f);

        // Assert: a 1.0 strength on near-black lifts it less than a 2.0 strength (which halves to 1.0 effective).
        int halfLift = blackTop.R - nearBlack.R;
        int fullLift = fullTop.R - nearBlack.R;
        halfLift.Should().BeLessThan(fullLift);
        halfLift.Should().BeGreaterThan(0);
        greyTop.R.Should().BeGreaterThan(blackTop.R);
    }

    [Fact]
    public void For_PreservesAlpha()
    {
        // Arrange
        ColorRgba translucent = new(90, 160, 220, 96);

        // Act
        (ColorRgba top, ColorRgba bottom) = ShadeRamp.For(translucent);

        // Assert
        top.A.Should().Be(96);
        bottom.A.Should().Be(96);
    }
}
