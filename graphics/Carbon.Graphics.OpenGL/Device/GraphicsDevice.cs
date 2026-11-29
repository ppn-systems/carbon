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
    public bool IsActive => !_disposed;

    /// <summary>
    /// Initializes a new instance of the <see cref="GraphicsDevice"/> class wrapping a Silk.NET OpenGL instance.
    /// </summary>
    /// <param name="gl">The OpenGL API instance.</param>
    public GraphicsDevice(GL gl)
    {
        this.Gl = gl ?? throw new ArgumentNullException(nameof(gl));
        this.StateCache = new GlStateCache(gl);
        this.Capabilities = new GraphicsCapabilities(gl);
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
        this.Gl.ClearColor(color.X, color.Y, color.Z, color.W);
    }

    /// <inheritdoc/>
    public void Clear(ClearBufferMask mask)
    {
        ObjectDisposedException.ThrowIf(_disposed, this);
        this.Gl.Clear(mask);
    }

    /// <inheritdoc/>
    public void SetBlendState(in BlendState state)
    {
        ObjectDisposedException.ThrowIf(_disposed, this);
        this.StateCache.SetBlendState(state);
    }

    /// <inheritdoc/>
    public void SetDepthStencilState(in DepthStencilState state)
    {
        ObjectDisposedException.ThrowIf(_disposed, this);
        this.StateCache.SetDepthStencilState(state);
    }

    /// <inheritdoc/>
    public void SetScissor(bool enabled, int x = 0, int y = 0, uint width = 0, uint height = 0)
    {
        ObjectDisposedException.ThrowIf(_disposed, this);
        this.StateCache.SetScissor(enabled, x, y, width, height);
    }

    /// <inheritdoc/>
    public void SetShader(IShader shader)
    {
        ObjectDisposedException.ThrowIf(_disposed, this);
        ArgumentNullException.ThrowIfNull(shader, nameof(shader));
        shader.Bind();
    }

    /// <inheritdoc/>
    public void SetTexture(int textureUnit, ITexture texture)
    {
        ObjectDisposedException.ThrowIf(_disposed, this);
        ArgumentNullException.ThrowIfNull(texture, nameof(texture));
        texture.Bind(textureUnit);
    }

    /// <inheritdoc/>
    public long DrawCallCount { get; private set; }

    /// <inheritdoc/>
    public unsafe void DrawElements(PrimitiveType primitiveType, uint indexCount, DrawElementsType indexType, nuint indexOffset = 0)
    {
        ObjectDisposedException.ThrowIf(_disposed, this);
        this.DrawCallCount++;
        this.Gl.DrawElements(primitiveType, indexCount, indexType, (void*)indexOffset);
    }

    /// <inheritdoc/>
    public void DrawArrays(PrimitiveType primitiveType, int first, uint vertexCount)
    {
        ObjectDisposedException.ThrowIf(_disposed, this);
        this.DrawCallCount++;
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
