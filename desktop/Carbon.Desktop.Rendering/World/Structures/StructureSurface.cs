// Copyright (c) 2026 PPN Systems. All rights reserved.

using Carbon.Graphics.Batching.Common;
using Carbon.Graphics.Batching.Geometry;
using Carbon.Graphics.Batching.Procedural;

namespace Carbon.Desktop.Rendering.World.Structures;

/// <summary>
/// Where a structure baker writes its quads: the mesh of a chunk, or the batch of a frame at the alpha of a preview.
/// </summary>
internal readonly record struct StructureSurface(ChunkMeshBuilder? Mesh, GeometryBatch? Batch, byte Alpha)
{
    /// <summary>Adds a quad. An empty or clear one is left out.</summary>
    public void Rect(float x, float y, float w, float h, ColorRgba col)
    {
        if (w <= 0f || h <= 0f || col.A == 0)
        {
            return;
        }

        ColorRgba c = this.Alpha == 255
            ? col
            : new ColorRgba(col.R, col.G, col.B, (byte)(col.A * this.Alpha / 255));
        RectangleF rect = new(x, y, w, h);
        if (this.Mesh is not null)
        {
            this.Mesh.AddRectangle(in rect, c);
        }
        else
        {
            this.Batch?.FillRectangle(rect, c);
        }
    }
}
