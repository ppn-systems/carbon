// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Collections.Generic;
using System.Linq;
using System.Reflection;
using Carbon.Graphics.Batching.Common;
using Carbon.Graphics.Batching.Geometry;
using Carbon.Graphics.Batching.Vertices;
using Carbon.Graphics.OpenGL.Device;
using Carbon.Testing;

namespace Carbon.Desktop.Tests.Fakes;

/// <summary>A real <see cref="GeometryBatch"/> over the headless GL, whose pending vertices a test can read back.</summary>
internal sealed class GeometryCapture : IDisposable
{
    private static readonly FieldInfo s_vertices = Field("_vertices");
    private static readonly FieldInfo s_count = Field("_vertexCount");

    private readonly GraphicsDevice _device = new(HeadlessGl.Create());

    public GeometryCapture() => this.Batch = new GeometryBatch(_device);

    public GeometryBatch Batch { get; }

    /// <summary>Runs <paramref name="draw"/> in a fresh pass and returns what it put in the batch.</summary>
    public IReadOnlyList<VertexColor> Draw(Action<GeometryBatch> draw)
    {
        this.Batch.Begin();
        draw(this.Batch);
        VertexColor[] result = [.. ((VertexColor[])s_vertices.GetValue(this.Batch)!).Take((int)s_count.GetValue(this.Batch)!)];
        this.Batch.End();
        return result;
    }

    /// <summary>The packed value <see cref="VertexColor.Color"/> holds for <paramref name="color"/>.</summary>
    public static uint Packed(ColorRgba color) => color.PackedValue;

    public void Dispose()
    {
        this.Batch.Dispose();
        _device.Dispose();
    }

    private static FieldInfo Field(string name) =>
        typeof(GeometryBatch).GetField(name, BindingFlags.Instance | BindingFlags.NonPublic)
        ?? throw new InvalidOperationException($"GeometryBatch no longer has a field named {name}.");
}
