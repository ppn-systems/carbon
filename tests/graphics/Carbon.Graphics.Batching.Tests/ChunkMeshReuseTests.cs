// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using Carbon.Graphics.Batching.Common;
using Carbon.Graphics.Batching.Procedural;
using Carbon.Graphics.OpenGL.Device;
using FluentAssertions;
using Silk.NET.OpenGL;
using Xunit;

namespace Carbon.Graphics.Batching.Tests;

public sealed class ChunkMeshReuseTests : IDisposable
{
    private readonly GL _gl = Carbon.Testing.HeadlessGl.Create();
    private readonly GraphicsDevice _device;
    private readonly ChunkMeshBuilder _builder = new();
    private readonly RectangleF _bounds = new(0f, 0f, 32f, 32f);

    public ChunkMeshReuseTests() => _device = new GraphicsDevice(_gl);

    public void Dispose()
    {
        _device.Dispose();
        _gl.Dispose();
    }

    [Theory]
    [InlineData(10)]
    [InlineData(100)]
    [InlineData(112)] // the eighth of room that a first upload leaves
    public void Build_InPlaceOfAMeshWithRoomForIt_TakesItsBuffers(int tiles)
    {
        ChunkMesh2D old = this.Mesh(100);

        ChunkMesh2D next = this.Mesh(tiles, old);

        next.VertexCapacity.Should().Be(old.VertexCapacity);
        next.IndexCount.Should().Be((uint)tiles * 6);
        FluentActions.Invoking(old.DrawBase).Should().Throw<ObjectDisposedException>("its buffers are the new mesh's");
        old.Dispose();
        next.DrawBase();
        next.Dispose();
    }

    [Fact]
    public void Build_InPlaceOfAMeshWithoutRoomForIt_LeavesThatMeshWhole()
    {
        ChunkMesh2D old = this.Mesh(100);

        ChunkMesh2D next = this.Mesh(200, old);

        next.VertexCapacity.Should().BeGreaterThanOrEqualTo(800u);
        old.DrawBase();
        old.Dispose();
        next.Dispose();
    }

    private ChunkMesh2D Mesh(int tiles, ChunkMesh2D? replaced = null)
    {
        for (int i = 0; i < tiles; i++)
        {
            _builder.AddRectangle(new RectangleF(i, 0f, 1f, 1f), ColorRgba.White);
        }

        return _builder.Build(_device, _bounds, replaced);
    }
}
