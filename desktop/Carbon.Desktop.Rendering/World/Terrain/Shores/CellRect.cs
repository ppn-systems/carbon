// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using Carbon.Graphics.Batching.Common;
using Carbon.Graphics.Batching.Procedural;

namespace Carbon.Desktop.Rendering.World.Terrain.Shores;

/// <summary>The cell of one tile: everything painted into it is cut at its border.</summary>
internal readonly record struct CellRect(float Left, float Top, float Size)
{
    /// <summary>The east border.</summary>
    public float Right => this.Left + this.Size;

    /// <summary>The south border.</summary>
    public float Bottom => this.Top + this.Size;

    /// <summary>Adds the part of a rectangle that lies in the cell.</summary>
    public void Fill(ChunkMeshBuilder builder, float x, float y, float width, float height, ColorRgba color, float mark = 0f)
    {
        float left = MathF.Max(x, this.Left);
        float top = MathF.Max(y, this.Top);
        float right = MathF.Min(x + width, this.Right);
        float bottom = MathF.Min(y + height, this.Bottom);
        if (right > left && bottom > top)
        {
            builder.AddRectangle(new RectangleF(left, top, right - left, bottom - top), color, mark);
        }
    }
}
