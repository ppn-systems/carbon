// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Collections.Generic;
using System.Numerics;
using Carbon.Desktop.Rendering.Atmospherics;
using Carbon.Desktop.Rendering.World.Terrain.Underground;
using Carbon.Graphics.Batching.Common;
using Carbon.Graphics.Batching.Geometry;
using Carbon.Maps.Caverns;
using Carbon.Maps.Caverns.Motherlodes;
using Carbon.Maps.Streaming;
using Carbon.Primitives.Math;

namespace Carbon.Desktop.Rendering.World.Underground;

/// <summary>
/// The seam of a motherlode in the rock of the last tunnel (ADR-194 D7): thin veins of its ore on the walls, which glow low
/// in the dark and lead to it. It stays when the mass is broken. Allocates nothing once the pocket is known.
/// </summary>
internal static class MotherlodeSeam
{
    /// <summary>The most lights the seam sheds at once.</summary>
    public const int MostLights = 8;

    private const uint Salt = 0x5EA3u;
    private const float LightSpan = 92f;
    private const int Turns = 4;

    /// <summary>Draws the seams in view and sheds their light.</summary>
    public static void Draw(
        GeometryBatch batch, ChunkWorld2D world, List<PointLight> lights, in RectangleF view, float time, bool still,
        bool collectLights)
    {
        if (world.Generator is not ICavernPocketSites sites)
        {
            return;
        }

        float tileSize = world.TileSize;
        float cell = sites.PocketStride * tileSize;
        int lit = 0;
        for (int cy = (int)MathF.Floor(view.Y / cell); cy <= (int)MathF.Floor((view.Y + view.Height) / cell); cy++)
        {
            for (int cx = (int)MathF.Floor(view.X / cell); cx <= (int)MathF.Floor((view.X + view.Width) / cell); cx++)
            {
                if (sites.MotherlodeOf(cx, cy) is { } site)
                {
                    lit = DrawSeam(batch, site, tileSize, lights, in view, time, still, collectLights, lit);
                }
            }
        }
    }

    private static int DrawSeam(
        GeometryBatch batch, MotherlodeSite site, float tileSize, List<PointLight> lights, in RectangleF view, float time,
        bool still, bool collectLights, int lit)
    {
        ColorRgba ore = MotherlodePalette.Unpack(site.OreColor);
        float pixel = WildPixels.Of(batch);
        ReadOnlySpan<(int X, int Y)> seam = site.Seam.Span;
        for (int i = 0; i < seam.Length; i++)
        {
            Vector2 corner = new(seam[i].X * tileSize, seam[i].Y * tileSize);
            if (corner.X < view.X - tileSize || corner.X > view.X + view.Width ||
                corner.Y < view.Y - tileSize || corner.Y > view.Y + view.Height)
            {
                continue;
            }

            uint draw = CellHash.Of(seam[i].X, seam[i].Y, Salt);
            // The seam breathes, each tile a little after the one before.
            float breath = still ? 0.8f : 0.75f + (0.25f * DeterministicMath.Sin((time * 1.3f) - (i * 0.45f)));
            Vein(batch, corner, tileSize, draw, ore, breath, pixel);
            if (collectLights && lit < MostLights && (i % 2) == 0)
            {
                lit++;
                lights.Add(new PointLight(
                    corner + new Vector2(tileSize * 0.5f, tileSize * 0.6f), LightSpan, ore, 0.9f * breath, Unnaming: true));
            }
        }

        return lit;
    }

    // A thick crooked band of ore across the tile in a soft halo, studded with nuggets.
    private static void Vein(
        GeometryBatch batch, Vector2 corner, float tileSize, uint draw, ColorRgba ore, float breath, float pixel)
    {
        float scale = tileSize / 32f;
        batch.FillRadialGradient(
            corner + (new Vector2(16f, 18f) * scale), 28f * scale, ore.WithAlpha((byte)(95f * breath)), ore.WithAlpha(0), 14, 0.75f);
        ColorRgba bright = Lighten(ore, 0.55f).WithAlpha((byte)(255f * breath));
        ColorRgba line = ore.WithAlpha((byte)(245f * breath));
        Vector2 at = corner + (new Vector2(0f, 11f + (draw % 11u)) * scale);
        for (int turn = 0; turn < Turns; turn++)
        {
            uint bits = draw >> (4 + (turn * 5));
            Vector2 next = at + (new Vector2(8f, (int)(bits % 9u) - 4f) * scale);
            next.Y = Math.Clamp(next.Y, corner.Y + (5f * scale), corner.Y + (27f * scale));
            Vector2 from = WildPixels.Snap(at, pixel);
            Vector2 to = WildPixels.Snap(next, pixel);
            batch.DrawLine(from, to, new ColorRgba(14, 8, 8, 215), pixel * 5f);
            batch.DrawLine(from, to, line, pixel * (turn is 1 or 2 ? 3f : 2f));
            batch.DrawLine(from, to, bright, pixel);
            if ((bits & 1u) == 0u)
            {
                Nugget(batch, next + (new Vector2(0f, (bits & 32u) == 0u ? -3f : 3f) * scale), (3f + (bits % 3u)) * scale, line, bright, pixel);
            }

            at = next;
        }
    }

    private static void Nugget(GeometryBatch batch, Vector2 at, float size, ColorRgba ore, ColorRgba bright, float pixel)
    {
        Vector2 top = WildPixels.Snap(at + new Vector2(0f, -size * 1.2f), pixel);
        Vector2 left = WildPixels.Snap(at + new Vector2(-size, 0f), pixel);
        Vector2 right = WildPixels.Snap(at + new Vector2(size, 0f), pixel);
        Vector2 low = WildPixels.Snap(at + new Vector2(0f, size), pixel);
        batch.FillTriangle(top, left, low, ore);
        batch.FillTriangle(top, low, right, ore);
        batch.FillTriangle(top, left, at, bright);
        ColorRgba outline = new(14, 8, 8, 215);
        batch.DrawLine(top, left, outline, pixel);
        batch.DrawLine(left, low, outline, pixel);
        batch.DrawLine(low, right, outline, pixel);
        batch.DrawLine(right, top, outline, pixel);
    }

    private static ColorRgba Lighten(ColorRgba colour, float share) =>
        new(
            (byte)float.Lerp(colour.R, 255f, share),
            (byte)float.Lerp(colour.G, 255f, share),
            (byte)float.Lerp(colour.B, 255f, share));
}
