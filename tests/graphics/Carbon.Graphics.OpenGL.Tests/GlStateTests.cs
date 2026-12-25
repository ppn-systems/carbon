// Copyright (c) 2026 PPN Systems. All rights reserved.

using System.Linq;
using Carbon.Graphics.OpenGL.States;
using FluentAssertions;
using Silk.NET.OpenGL;
using Xunit;

namespace Carbon.Graphics.OpenGL.Tests;

public sealed class GlStateTests
{
    [Fact]
    public void BlendState_NonPremultiplied_HasExpectedSourceAndDestinationFactors()
    {
        // Act
        BlendState state = BlendState.NonPremultiplied;

        // Assert
        state.ColorSource.Should().Be(BlendingFactor.SrcAlpha);
        state.ColorDestination.Should().Be(BlendingFactor.OneMinusSrcAlpha);
        state.AlphaSource.Should().Be(BlendingFactor.SrcAlpha);
        state.AlphaDestination.Should().Be(BlendingFactor.OneMinusSrcAlpha);
    }

    [Fact]
    public void BlendState_Additive_HasOneDestinationFactor()
    {
        // Act
        BlendState state = BlendState.Additive;

        // Assert
        state.ColorSource.Should().Be(BlendingFactor.SrcAlpha);
        state.ColorDestination.Should().Be(BlendingFactor.One);
    }

    [Fact]
    public void GlStateCache_FirstBlendState_IsAlwaysAppliedAndInvalidatable()
    {
        using GL gl = RecordingGl.Create();
        GlStateCache cache = new(gl);

        cache.SetBlendState(default);
        RecordingGl.StateCalls.Should().Contain(c => c.Name == "glBlendFuncSeparate");

        RecordingGl.StateCalls.Clear();
        cache.Invalidate();
        cache.Viewport.Should().Be((-1, -1, 0u, 0u));

        cache.SetBlendState(default);
        RecordingGl.StateCalls.Should().Contain(c => c.Name == "glBlendFuncSeparate");
    }

    [Fact]
    public void GlStateCache_InvalidateProgram_ResetsCachedProgramHandle()
    {
        using GL gl = RecordingGl.Create();
        GlStateCache cache = new(gl);

        cache.UseProgram(7);
        RecordingGl.StateCalls.Should().ContainSingle(c => c.Name == "glUseProgram" && c.Arg0 == 7);

        cache.InvalidateProgram(7);
        cache.UseProgram(7);
        RecordingGl.StateCalls.Count(c => c.Name == "glUseProgram" && c.Arg0 == 7).Should().Be(2);
    }
}
