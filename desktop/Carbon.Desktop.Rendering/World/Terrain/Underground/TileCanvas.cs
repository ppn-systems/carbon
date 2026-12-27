// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using Carbon.Graphics.Batching.Common;
using Carbon.Graphics.Batching.Procedural;

namespace Carbon.Desktop.Rendering.World.Terrain.Underground;

/// <summary>
/// The square of one tile being baked. A rectangle is given in world units of the 32-unit tile grid and only what of it
/// lies in the square is laid, so that whatever a picture spans, each tile draws its own part and the order of baking does
/// not matter.
/// </summary>
internal readonly struct TileCanvas(ChunkMeshBuilder builder, int tileX, int tileY, float tileSize)
{
    /// <summary>The side of a tile in the units the pictures are drawn in.</summary>
    public const float Side = 32f;

    /// <summary>Gets the left edge of the square in picture units.</summary>
    public float Left => tileX * Side;

    /// <summary>Gets the top edge of the square in picture units.</summary>
    public float Top => tileY * Side;

    /// <summary>Gets the tile's column.</summary>
    public int TileX => tileX;

    /// <summary>Gets the tile's row.</summary>
    public int TileY => tileY;

    /// <summary>Lays what of the rectangle from (x0, y0) to (x1, y1) lies in this square.</summary>
    public void Fill(float x0, float y0, float x1, float y1, ColorRgba color)
    {
        float left = MathF.Max(x0, this.Left);
        float top = MathF.Max(y0, this.Top);
        float right = MathF.Min(x1, this.Left + Side);
        float bottom = MathF.Min(y1, this.Top + Side);
        if (right <= left || bottom <= top)
        {
            return;
        }

        float scale = tileSize / Side;
        builder.AddRectangle(new RectangleF(left * scale, top * scale, (right - left) * scale, (bottom - top) * scale), color);
    }

    /// <summary>Lays a rectangle given from the square's own top left corner.</summary>
    public void Local(float x, float y, float width, float height, ColorRgba color) =>
        this.Fill(this.Left + x, this.Top + y, this.Left + x + width, this.Top + y + height, color);
}
