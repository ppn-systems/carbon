// Copyright (c) 2026 PPN Systems. All rights reserved.

using Carbon.Graphics.OpenGL.States;
using FluentAssertions;
using Silk.NET.OpenGL;
using Xunit;

namespace Carbon.Graphics.OpenGL.Tests;

public sealed class GlBlendStateTests
{
    [Fact]
    public void BlendState_PredefinedPresets_ShouldHaveExpectedFactors()
    {
        // NonPremultiplied
        BlendState.NonPremultiplied.ColorSource.Should().Be(BlendingFactor.SrcAlpha);
        BlendState.NonPremultiplied.ColorDestination.Should().Be(BlendingFactor.OneMinusSrcAlpha);

        // Additive
        BlendState.Additive.ColorSource.Should().Be(BlendingFactor.SrcAlpha);
        BlendState.Additive.ColorDestination.Should().Be(BlendingFactor.One);

        // Opaque
        BlendState.Opaque.ColorSource.Should().Be(BlendingFactor.One);
        BlendState.Opaque.ColorDestination.Should().Be(BlendingFactor.Zero);
    }

    [Fact]
    public void BlendState_ValueEquality_ShouldWorkAsExpected()
    {
        BlendState custom1 = new(BlendingFactor.SrcAlpha, BlendingFactor.One, BlendingFactor.One, BlendingFactor.Zero);
        BlendState custom2 = new(BlendingFactor.SrcAlpha, BlendingFactor.One, BlendingFactor.One, BlendingFactor.Zero);

        custom1.Should().Be(custom2);
        (custom1 == custom2).Should().BeTrue();
    }
}
