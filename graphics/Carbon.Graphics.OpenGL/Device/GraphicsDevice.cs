// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Numerics;
using Carbon.Graphics.OpenGL.Abstractions;
using Carbon.Graphics.OpenGL.States;
using Silk.NET.OpenGL;

namespace Carbon.Graphics.OpenGL.Device;

/// <summary>
/// Primary hardware graphics device orchestrating the OpenGL pipeline, state caching, and draw commands.
/// </summary>
public sealed class GraphicsDevice : IGraphicsDevice
{
    private bool _disposed;

    /// <inheritdoc/>
    public GL Gl { get; }

    /// <inheritdoc/>
    public GlStateCache StateCache { get; }

    /// <inheritdoc/>
    public GraphicsCapabilities Capabilities { get; }

    /// <inheritdoc/>
    public GraphicsProfile Profile { get; }

    /// <inheritdoc/>
    public bool IsActive => !_disposed;

    /// <summary>
    /// Initializes a new instance of the <see cref="GraphicsDevice"/> class wrapping a Silk.NET OpenGL instance.
    /// </summary>
    /// <param name="gl">The OpenGL API instance.</param>
    /// <param name="profile">The profile of the context <paramref name="gl"/> belongs to.</param>
    public GraphicsDevice(GL gl, GraphicsProfile profile = GraphicsProfile.Core33)
    {
        this.Gl = gl ?? throw new ArgumentNullException(nameof(gl));
        this.StateCache = new GlStateCache(gl);
        this.Capabilities = new GraphicsCapabilities(gl);
        this.Profile = profile;
    }

    /// <inheritdoc/>
    public void SetViewport(int x, int y, uint width, uint height)
    {
        ObjectDisposedException.ThrowIf(_disposed, this);
        this.StateCache.SetViewport(x, y, width, height);
    }

    /// <inheritdoc/>
    public void SetClearColor(in Vector4 color)
    {
        ObjectDisposedException.ThrowIf(_disposed, this);
        this.StateCache.SetClearColor(in color);
    }

    /// <inheritdoc/>
    public void Clear(ClearBufferMask mask)
    {
        ObjectDisposedException.ThrowIf(_disposed, this);
        this.Gl.Clear(mask);
    }

    /// <inheritdoc/>
    public long DrawCallCount { get; private set; }

    /// <inheritdoc/>
    public long VertexCount { get; private set; }

    /// <inheritdoc/>
    public unsafe void DrawElements(PrimitiveType primitiveType, uint indexCount, DrawElementsType indexType, nuint indexOffset = 0)
    {
        ObjectDisposedException.ThrowIf(_disposed, this);
        this.DrawCallCount++;
        this.VertexCount += indexCount;
        this.Gl.DrawElements(primitiveType, indexCount, indexType, (void*)indexOffset);
    }

    /// <inheritdoc/>
    public void DrawArrays(PrimitiveType primitiveType, int first, uint vertexCount)
    {
        ObjectDisposedException.ThrowIf(_disposed, this);
        this.DrawCallCount++;
        this.VertexCount += vertexCount;
        this.Gl.DrawArrays(primitiveType, first, vertexCount);
    }

    /// <inheritdoc/>
    public void Dispose()
    {
        if (!_disposed)
        {
            this.StateCache.Invalidate();
            _disposed = true;
            GC.SuppressFinalize(this);
        }
    }
}
