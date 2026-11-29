// Copyright (c) 2026 PPN Systems. All rights reserved.

using Carbon.Graphics.OpenGL.Abstractions;
using Carbon.Graphics.OpenGL.Device;
using Carbon.Graphics.OpenGL.States;
using FluentAssertions;
using Silk.NET.OpenGL;
using Xunit;

namespace Carbon.Graphics.OpenGL.Tests;

public sealed class GraphicsDeviceTests
{
    [Fact]
    public void IGraphicsDevice_ExposesCapabilitiesStateCacheAndDrawCallCount()
    {
        using GL gl = RecordingGl.Create();
        using IGraphicsDevice device = new GraphicsDevice(gl);

        device.IsActive.Should().BeTrue();
        device.Gl.Should().BeSameAs(gl);
        device.StateCache.Should().NotBeNull();
        device.Capabilities.Should().NotBeNull();
        device.Capabilities.Renderer.Should().Be("Unknown");
        device.DrawCallCount.Should().Be(0L);

        device.SetBlendState(BlendState.AlphaBlend);
        device.SetDepthStencilState(DepthStencilState.DepthRead);
        device.SetScissor(enabled: true, x: 1, y: 2, width: 100, height: 50);

        device.StateCache.CurrentBlendState.Should().Be(BlendState.AlphaBlend);
        device.StateCache.CurrentDepthState.Should().Be(DepthStencilState.DepthRead);
        device.StateCache.Scissor.Should().Be((1, 2, 100u, 50u, true));

        device.DrawArrays(PrimitiveType.Triangles, 0, 3);
        device.DrawElements(PrimitiveType.Triangles, 6, DrawElementsType.UnsignedInt);
        device.DrawCallCount.Should().Be(2L);
    }
}
