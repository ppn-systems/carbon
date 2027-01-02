// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Numerics;
using Carbon.App.Rendering.Atmospherics;
using Carbon.App.Rendering.Camera;
using Carbon.Graphics.Batching.Common;
using Carbon.Graphics.Batching.Geometry;
using Carbon.Maps.Biomes;
using Carbon.Maps.Data;
using Carbon.Maps.Streaming;

namespace Carbon.App.Rendering.World.Underground;

/// <summary>
/// The melt that drifts on the baked lava in view, under the figures. Its bubbles and its light are
/// <see cref="DeepGlows"/>'s. It is not drawn when the lava is to be quiet.
/// Allocation-free.
/// </summary>
internal static class LavaSurface
{
    private static readonly ColorRgba s_melt = new(0xFF, 0x9A, 0x22, 255);

    /// <summary>Draws the lava of the view and adds its light.</summary>
    public static void Draw(GeometryBatch batch, ChunkWorld2D world, in ViewBounds view, float time)
    {
        ArgumentNullException.ThrowIfNull(batch);
        ArgumentNullException.ThrowIfNull(world);
        float size = world.TileSize;
        int left = (int)MathF.Floor(view.MinX / size) - 1;
        int top = (int)MathF.Floor(view.MinY / size) - 1;
        int right = (int)MathF.Floor(view.MaxX / size) + 1;
        int bottom = (int)MathF.Floor(view.MaxY / size) + 1;
        for (int ty = top; ty <= bottom; ty++)
        {
            for (int tx = left; tx <= right; tx++)
            {
                if (IsLava(world, tx, ty))
                {
                    Move(batch, world, tx, ty, size, time);
                }
            }
        }
    }

    private static bool IsLava(ChunkWorld2D world, int tileX, int tileY)
    {
        MapTile tile = world.Ground.PeekTile(tileX, tileY);
        return BiomeLand.IsLava(in tile);
    }

    // The melt creeps one way in a band, away from every shore: only a tile with lava on all sides of it carries one.
    private static void Move(GeometryBatch batch, ChunkWorld2D world, int tx, int ty, float size, float time)
    {
        int place = (ty * 7919) + tx;
        float seed = AmbientAnimator.Hash01(3001u, place);
        if (seed > 0.6f || !(IsLava(world, tx - 1, ty) && IsLava(world, tx + 1, ty) && IsLava(world, tx, ty - 1) && IsLava(world, tx, ty + 1)))
        {
            return;
        }

        float scale = size / 32f;
        Vector2 corner = new(tx * size, ty * size);
        float along = ((time * (0.05f + (0.06f * seed))) + seed) % 1f;
        float x = along * 24f;
        float y = AmbientAnimator.Hash01(3002u, place) * 30f;
        byte shine = (byte)(MathF.Sin(along * MathF.PI) * 200f);
        Fill(batch, corner, scale, x, y, 8f, 2f, s_melt with { A = shine });
        Fill(batch, corner, scale, x + 2f, y + 2f, 6f, 2f, s_melt with { A = (byte)(shine / 2) });
    }

    private static void Fill(GeometryBatch batch, Vector2 corner, float scale, float x, float y, float width, float height, ColorRgba color) =>
        batch.FillRectangle(new RectangleF(corner.X + (x * scale), corner.Y + (y * scale), width * scale, height * scale), color);
}
