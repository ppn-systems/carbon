// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Numerics;
using Carbon.Graphics.Batching.Common;
using Carbon.Maps.Data;

namespace Carbon.Desktop.Rendering.World.Terrain;

/// <summary>A rectangle of chunk coordinates, both ends included.</summary>
internal readonly record struct ChunkRange(int MinX, int MinY, int MaxX, int MaxY)
{
    /// <summary>
    /// How far, in tiles, anything that stands on a chunk may reach beyond it: a piece is drawn from its anchor over its
    /// footprint and a little past that. The widest piece, a hot spring's pool, is seven tiles from its anchor.
    /// </summary>
    public const int OverhangTiles = 6;

    /// <summary>
    /// How far all but a wide piece reaches. A chunk farther off than this is drawn only when it holds a wide one, so the
    /// others cost no draw call and no vertex.
    /// </summary>
    public const int UsualOverhangTiles = 2;

    /// <summary>Gets the middle of the range in chunk units.</summary>
    public Vector2 Centre => new((this.MinX + this.MaxX) * 0.5f, (this.MinY + this.MaxY) * 0.5f);

    /// <summary>Gets the chunks a view in world units touches, its edges included as the terrain pass culls.</summary>
    public static ChunkRange Seen(in RectangleF view, float tileSize)
    {
        float span = Chunk2D.Size * tileSize;
        return new ChunkRange(
            (int)MathF.Ceiling(view.X / span) - 1,
            (int)MathF.Ceiling(view.Y / span) - 1,
            (int)MathF.Floor((view.X + view.Width) / span),
            (int)MathF.Floor((view.Y + view.Height) / span));
    }

    /// <summary>Gets the chunks whose standing pieces can show in a view: the view grown by <paramref name="tiles"/>.</summary>
    public static ChunkRange Reaching(in RectangleF view, float tileSize, int tiles = OverhangTiles)
    {
        float reach = tiles * tileSize;
        return Seen(new RectangleF(view.X - reach, view.Y - reach, view.Width + (2f * reach), view.Height + (2f * reach)), tileSize);
    }

    /// <summary>
    /// Gets the chunks a bake of a chunk reads, itself and its eight neighbours; they are also those whose bakes read it.
    /// </summary>
    public static ChunkRange Read(int chunkX, int chunkY) => new ChunkRange(chunkX, chunkY, chunkX, chunkY).Grown(1);

    /// <summary>Gets whether the chunk lies in the range.</summary>
    public bool Contains(int chunkX, int chunkY) =>
        chunkX >= this.MinX && chunkX <= this.MaxX && chunkY >= this.MinY && chunkY <= this.MaxY;

    /// <summary>Gets the range with a ring of chunks around it.</summary>
    public ChunkRange Grown(int ring) => new(this.MinX - ring, this.MinY - ring, this.MaxX + ring, this.MaxY + ring);
}
