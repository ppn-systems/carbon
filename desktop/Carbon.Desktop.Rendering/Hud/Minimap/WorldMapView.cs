// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Numerics;
using Carbon.Graphics.Batching.Common;
using Carbon.Maps.Data;

namespace Carbon.Desktop.Rendering.Hud.Minimap;

/// <summary>
/// Projects world coordinates to the World Map modal viewport (aspect-preserving, pannable and smoothly zoomable)
/// and un-projects screen clicks back into exact world tile coordinates.
/// </summary>
internal readonly record struct WorldMapView(float CenterTileX, float CenterTileY, float RadiusTiles, RectangleF MapRect)
{
    /// <summary>Screen pixels per world tile (locked cleanly so tiles stay square).</summary>
    public float PixelsPerTile => this.MapRect.Height / MathF.Max(1f, this.RadiusTiles * 2f);

    /// <summary>Horizontal half-extent in world tiles covered by <see cref="MapRect"/>.</summary>
    public float HalfTilesX => this.MapRect.Width * 0.5f / MathF.Max(0.001f, this.PixelsPerTile);

    /// <summary>First visible world tile column.</summary>
    public float MinTileX => this.CenterTileX - this.HalfTilesX;

    /// <summary>Last visible world tile column.</summary>
    public float MaxTileX => this.CenterTileX + this.HalfTilesX;

    /// <summary>First visible world tile row.</summary>
    public float MinTileY => this.CenterTileY - this.RadiusTiles;

    /// <summary>Last visible world tile row.</summary>
    public float MaxTileY => this.CenterTileY + this.RadiusTiles;

    /// <summary>Projects fractional world tiles to screen canvas coordinates.</summary>
    public Vector2 Project(float tileX, float tileY) =>
        new(
            this.MapRect.X + ((tileX - this.MinTileX) * this.PixelsPerTile),
            this.MapRect.Y + ((tileY - this.MinTileY) * this.PixelsPerTile));

    /// <summary>Projects world units to screen canvas coordinates.</summary>
    public Vector2 ProjectWorld(Vector2 worldPos, float tileSize) =>
        this.Project(worldPos.X / tileSize, worldPos.Y / tileSize);

    /// <summary>Converts a screen canvas point inside <see cref="MapRect"/> back into fractional tile coordinates.</summary>
    public (float TileX, float TileY) ScreenToTile(Vector2 screenPoint)
    {
        float ppt = MathF.Max(0.001f, this.PixelsPerTile);
        return (
            this.MinTileX + ((screenPoint.X - this.MapRect.X) / ppt),
            this.MinTileY + ((screenPoint.Y - this.MapRect.Y) / ppt));
    }

    /// <summary>Checks whether <paramref name="screenPoint"/> sits inside <see cref="MapRect"/> with optional inset.</summary>
    public bool IsInside(Vector2 screenPoint, float inset = 0f) =>
        screenPoint.X >= this.MapRect.X + inset && screenPoint.X <= this.MapRect.Right - inset &&
        screenPoint.Y >= this.MapRect.Y + inset && screenPoint.Y <= this.MapRect.Bottom - inset;

    /// <summary>Returns the inclusive chunk coordinate range intersecting the visible viewport.</summary>
    public (int MinX, int MinY, int MaxX, int MaxY) VisibleChunks() =>
        (
            Chunk2D.ToChunkCoord((int)MathF.Floor(this.MinTileX)),
            Chunk2D.ToChunkCoord((int)MathF.Floor(this.MinTileY)),
            Chunk2D.ToChunkCoord((int)MathF.Floor(this.MaxTileX)),
            Chunk2D.ToChunkCoord((int)MathF.Floor(this.MaxTileY))
        );
}
