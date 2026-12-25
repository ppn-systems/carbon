// Copyright (c) 2026 PPN Systems. All rights reserved.

using Carbon.Graphics.OpenGL.Device;
using FluentAssertions;
using Silk.NET.OpenGL;
using Xunit;

namespace Carbon.Graphics.OpenGL.Tests;

public sealed class GraphicsDeviceTests
{
    [Fact]
    public void GraphicsDevice_ExposesCapabilitiesStateCacheAndDrawCounters()
    {
        using GL gl = RecordingGl.Create();
        using GraphicsDevice device = new(gl);

        device.IsActive.Should().BeTrue();
        device.Gl.Should().BeSameAs(gl);
        device.StateCache.Should().NotBeNull();
        device.Capabilities.Should().NotBeNull();
        device.Capabilities.Renderer.Should().Be("Unknown");
        device.DrawCallCount.Should().Be(0L);
        device.VertexCount.Should().Be(0L);

        device.DrawArrays(PrimitiveType.Triangles, 0, 3);
        device.DrawElements(PrimitiveType.Triangles, 6, DrawElementsType.UnsignedInt);
        device.DrawCallCount.Should().Be(2L);
        device.VertexCount.Should().Be(9L, "a draw counts its vertices, an indexed one its indices");
    }
}
