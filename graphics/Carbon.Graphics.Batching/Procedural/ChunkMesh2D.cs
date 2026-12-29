// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using Carbon.Graphics.Batching.Common;
using Carbon.Graphics.OpenGL.Abstractions;
using Carbon.Graphics.OpenGL.Buffers;
using Carbon.Graphics.OpenGL.States;
using Silk.NET.OpenGL;
using VertexArray = Carbon.Graphics.OpenGL.Buffers.VertexArray;

namespace Carbon.Graphics.Batching.Procedural;

/// <summary>
/// Represents a pre-baked static GPU mesh for a procedural map chunk, rendering hundreds of tiles in one draw call a layer: the
/// base, and what is raised above it.
/// </summary>
public sealed class ChunkMesh2D : IDisposable
{
    private readonly IGraphicsDevice _device;
    private readonly VertexBuffer<GroundVertex> _vbo;
    private readonly IndexBuffer _ebo;
    private readonly VertexArray _vao;
    private bool _disposed;

    /// <summary>
    /// Gets the axis-aligned world bounding box for camera frustum culling.
    /// </summary>
    public RectangleF WorldBounds { get; }

    /// <summary>
    /// Gets the number of indices in this chunk mesh.
    /// </summary>
    public uint IndexCount { get; }

    /// <summary>
    /// Gets where the raised layer starts in the indices; <see cref="IndexCount"/> when the mesh has none.
    /// </summary>
    public uint RaisedStart { get; }

    /// <summary>
    /// Gets a value indicating whether this chunk contains no geometry.
    /// </summary>
    public bool IsEmpty => this.IndexCount == 0;

    /// <summary>Gets how many vertices the buffers were made for.</summary>
    internal uint VertexCapacity => _vbo.VertexCount;

    /// <summary>
    /// Initializes a new instance of the <see cref="ChunkMesh2D"/> class by uploading geometry to static GPU buffers.
    /// </summary>
    /// <param name="device">The graphics device.</param>
    /// <param name="worldBounds">The spatial bounds of the chunk.</param>
    /// <param name="vertices">The static vertex span.</param>
    /// <param name="indices">The static index span.</param>
    /// <param name="raisedStart">The index the raised layer starts at.</param>
    public ChunkMesh2D(
        IGraphicsDevice device,
        in RectangleF worldBounds,
        ReadOnlySpan<GroundVertex> vertices,
        ReadOnlySpan<uint> indices,
        int raisedStart)
    {
        _device = device ?? throw new ArgumentNullException(nameof(device));
        this.WorldBounds = worldBounds;
        this.IndexCount = (uint)indices.Length;
        ArgumentOutOfRangeException.ThrowIfNegative(raisedStart);
        ArgumentOutOfRangeException.ThrowIfGreaterThan(raisedStart, indices.Length);
        this.RaisedStart = (uint)raisedStart;

        GlStateCache stateCache = device.StateCache
            ?? throw new ArgumentException("The graphics device must expose a valid StateCache.", nameof(device));

        // Unbind any active VAO so new buffer allocations cannot corrupt previously bound VAO state
        stateCache.BindVertexArray(0);

        _vbo = new VertexBuffer<GroundVertex>(device.Gl, stateCache, WithRoomToGrow(vertices.Length), BufferUsage.StaticDraw);
        _ebo = new IndexBuffer(
            device.Gl, stateCache, WithRoomToGrow(indices.Length), DrawElementsType.UnsignedInt, BufferUsage.StaticDraw);
        _vao = new VertexArray(device.Gl, stateCache);

        _vao.AttachVertexBuffer(_vbo, GroundVertex.Layout);
        _vao.AttachIndexBuffer(_ebo);
        this.Upload(vertices, indices);
    }

    // Takes over the buffers of a mesh that Fits found large enough; that mesh is disposed from then on.
    private ChunkMesh2D(
        ChunkMesh2D replaced,
        in RectangleF worldBounds,
        ReadOnlySpan<GroundVertex> vertices,
        ReadOnlySpan<uint> indices,
        int raisedStart)
    {
        _device = replaced._device;
        this.WorldBounds = worldBounds;
        this.IndexCount = (uint)indices.Length;
        this.RaisedStart = (uint)raisedStart;
        (_vbo, _ebo, _vao) = (replaced._vbo, replaced._ebo, replaced._vao);
        replaced._disposed = true;
        this.Upload(vertices, indices);
    }

    /// <summary>
    /// Makes the mesh that replaces <paramref name="replaced"/> in its buffers, which costs the driver less than new ones;
    /// <see langword="null"/>, and <paramref name="replaced"/> untouched, when they were not made for that much.
    /// </summary>
    internal static ChunkMesh2D? TryReplace(
        ChunkMesh2D replaced,
        IGraphicsDevice device,
        in RectangleF worldBounds,
        ReadOnlySpan<GroundVertex> vertices,
        ReadOnlySpan<uint> indices,
        int raisedStart) =>
        !replaced._disposed && ReferenceEquals(replaced._device, device) &&
        (uint)vertices.Length <= replaced._vbo.VertexCount && (uint)indices.Length <= replaced._ebo.IndexCount
            ? new ChunkMesh2D(replaced, in worldBounds, vertices, indices, raisedStart)
            : null;

    // An eighth over what is first uploaded, so that a piece built on the chunk still fits. The store holds only what is
    // uploaded: each upload replaces it at its own size.
    private static uint WithRoomToGrow(int count) => (uint)Math.Max(1, count + (count >> 3));

    private void Upload(ReadOnlySpan<GroundVertex> vertices, ReadOnlySpan<uint> indices)
    {
        _vao.Bind();
        _vbo.ReplaceData(vertices);
        _ebo.ReplaceData(indices);

        // Reset active VAO binding to cleanly avoid cross-contamination
        _device.StateCache.BindVertexArray(0);
    }

    /// <summary>Draws the base layer in one draw call.</summary>
    public void DrawBase() => this.DrawRange(0, this.RaisedStart);

    /// <summary>Draws the raised layer in one draw call; nothing when the mesh has none.</summary>
    public void DrawRaised() => this.DrawRange(this.RaisedStart, this.IndexCount - this.RaisedStart);

    private void DrawRange(uint first, uint count)
    {
        ObjectDisposedException.ThrowIf(_disposed, this);

        if (count == 0)
        {
            return;
        }

        _vao.Bind();

        _device.DrawElements(PrimitiveType.Triangles, count, DrawElementsType.UnsignedInt, first * sizeof(uint));
    }

    /// <inheritdoc/>
    public void Dispose()
    {
        if (!_disposed)
        {
            _vbo.Dispose();
            _ebo.Dispose();
            _vao.Dispose();
            _disposed = true;
            GC.SuppressFinalize(this);
        }
    }
}
