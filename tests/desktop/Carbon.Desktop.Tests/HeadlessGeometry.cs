// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Reflection;
using System.Runtime.CompilerServices;
using Carbon.Graphics.Batching.Geometry;
using Carbon.Graphics.Batching.Vertices;

namespace Carbon.Desktop.Tests;

/// <summary>
/// A <see cref="GeometryBatch"/> without a GPU: it queues vertices as in a frame and is never flushed, so a test can read
/// what a painter queued. The batch cannot be built without a GL context, so its buffers are filled in by name.
/// </summary>
internal sealed class HeadlessGeometry
{
    private static readonly FieldInfo s_vertices = Field("_vertices");
    private static readonly FieldInfo s_indices = Field("_indices");
    private static readonly FieldInfo s_vertexCount = Field("_vertexCount");
    private static readonly FieldInfo s_indexCount = Field("_indexCount");
    private static readonly FieldInfo s_hasBegun = Field("_hasBegun");

    private readonly VertexColor[] _vertices = new VertexColor[32768];
    private readonly ushort[] _indices = new ushort[65536];

    public HeadlessGeometry(float minLineThickness = 0f)
    {
        this.Batch = (GeometryBatch)RuntimeHelpers.GetUninitializedObject(typeof(GeometryBatch));
        s_vertices.SetValue(this.Batch, _vertices);
        s_indices.SetValue(this.Batch, _indices);
        s_hasBegun.SetValue(this.Batch, true);
        this.Batch.MinLineThickness = minLineThickness;
    }

    public GeometryBatch Batch { get; }

    public int VertexCount => (int)s_vertexCount.GetValue(this.Batch)!;

    public ReadOnlySpan<VertexColor> Vertices => _vertices.AsSpan(0, this.VertexCount);

    public ReadOnlySpan<ushort> Indices => _indices.AsSpan(0, (int)s_indexCount.GetValue(this.Batch)!);

    /// <summary>Forgets what was queued. Allocates (boxing), so call it outside an allocation window.</summary>
    public void Clear()
    {
        s_vertexCount.SetValue(this.Batch, 0);
        s_indexCount.SetValue(this.Batch, 0);
    }

    /// <summary>As <see cref="Clear"/> without allocating, for steady-state measurements.</summary>
    public void Rewind()
    {
        ref int vertices = ref VertexCountOf(this.Batch);
        ref int indices = ref IndexCountOf(this.Batch);
        vertices = 0;
        indices = 0;
    }

    [UnsafeAccessor(UnsafeAccessorKind.Field, Name = "_vertexCount")]
    private static extern ref int VertexCountOf(GeometryBatch batch);

    [UnsafeAccessor(UnsafeAccessorKind.Field, Name = "_indexCount")]
    private static extern ref int IndexCountOf(GeometryBatch batch);

    private static FieldInfo Field(string name) =>
        typeof(GeometryBatch).GetField(name, BindingFlags.Instance | BindingFlags.NonPublic)
        ?? throw new InvalidOperationException($"GeometryBatch has no field {name}");
}
