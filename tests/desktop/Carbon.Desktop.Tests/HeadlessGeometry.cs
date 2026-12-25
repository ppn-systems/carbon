// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using Carbon.Desktop.Tests.Fakes;
using Carbon.Graphics.Batching.Geometry;
using Carbon.Graphics.Batching.Vertices;
using Carbon.Graphics.OpenGL.Device;
using Carbon.Testing;

namespace Carbon.Desktop.Tests;

/// <summary>
/// A <see cref="GeometryBatch"/> over the headless GL, left open: it queues vertices as in a frame, so a test can read
/// what a painter queued.
/// </summary>
internal sealed class HeadlessGeometry : IDisposable
{
    private readonly GraphicsDevice _device = new(HeadlessGl.Create());

    public HeadlessGeometry(float minLineThickness = 0f)
    {
        this.Batch = new GeometryBatch(_device) { MinLineThickness = minLineThickness };
        this.Batch.Begin();
    }

    public GeometryBatch Batch { get; }

    public int VertexCount => BatchContents.VertexCount(this.Batch);

    public ReadOnlySpan<VertexColor> Vertices => BatchContents.Vertices(this.Batch);

    public ReadOnlySpan<ushort> Indices => BatchContents.Indices(this.Batch);

    /// <summary>Forgets what was queued, without allocating.</summary>
    public void Clear()
    {
        this.Batch.End();
        this.Batch.Begin();
    }

    public void Dispose()
    {
        this.Batch.Dispose();
        _device.Dispose();
    }
}
