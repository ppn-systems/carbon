// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Collections.Generic;
using System.Numerics;
using Carbon.App.Rendering.Atmospherics;
using Carbon.App.Rendering.Camera;
using Carbon.App.Rendering.Common.LightingAndWeather;
using Carbon.Graphics.Batching.Common;
using Carbon.Graphics.Batching.Geometry;
using Carbon.Maps.Biomes;
using Carbon.Maps.Data;
using Carbon.Maps.Streaming;

namespace Carbon.App.Rendering.World.Underground;

/// <summary>
/// What lies on the baked lava in view, under the figures: the melt that drifts and bubbles, the warmth it spills on the
/// ground beside it and its light. When it is to be quiet nothing moves, and the warmth and the light stay.
/// Allocation-free.
/// </summary>
internal static class LavaSurface
{
    /// <summary>The most lights one view of lava adds.</summary>
    public const int MaxLights = 32;

    // The side of the square of tiles that shares one light.
    private const int Patch = 4;
    private const int HeatBands = 7;
    private const float BandWidth = 2f;
    private const float LightSpan = 200f;

    private static readonly ColorRgba s_melt = new(0xFF, 0x9A, 0x22, 255);
    private static readonly ColorRgba s_bright = new(0xFF, 0xD8, 0x6A, 255);
    private static readonly ColorRgba s_rim = new(0x7A, 0x22, 0x10, 255);
    private static readonly ColorRgba s_warmth = new(0xFF, 0x6A, 0x1C, 255);
    private static readonly ColorRgba s_light = new(255, 132, 56, 255);

    /// <summary>Draws the lava of the view and adds its light.</summary>
    public static void Draw(
        GeometryBatch batch, List<PointLight> lights, ChunkWorld2D world, in ViewBounds view, float time, bool quiet,
        bool collectLights)
    {
        ArgumentNullException.ThrowIfNull(batch);
        ArgumentNullException.ThrowIfNull(lights);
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
                    if (!quiet)
                    {
                        Move(batch, world, tx, ty, size, time);
                    }
                }
                else
                {
                    Warm(batch, world, tx, ty, size, quiet ? 0f : time);
                }
            }
        }

        if (collectLights)
        {
            Light(lights, world, (left, top, right, bottom), size, quiet ? 0f : time);
        }
    }

    private static bool IsLava(ChunkWorld2D world, int tileX, int tileY)
    {
        MapTile tile = world.Ground.PeekTile(tileX, tileY);
        return BiomeLand.IsLava(in tile);
    }

    // The melt creeps one way in a band to each tile, and now and then a bubble swells and breaks. Both keep clear of the
    // crust, so only a tile with lava on every side of it carries them to its edge.
    private static void Move(GeometryBatch batch, ChunkWorld2D world, int tx, int ty, float size, float time)
    {
        float scale = size / 32f;
        Vector2 corner = new(tx * size, ty * size);
        bool open = IsLava(world, tx - 1, ty) && IsLava(world, tx + 1, ty) && IsLava(world, tx, ty - 1) && IsLava(world, tx, ty + 1);
        float low = open ? 0f : 8f;
        float span = 32f - (2f * low);
        int place = (ty * 7919) + tx;
        for (int i = 0; i < 2; i++)
        {
            float seed = AmbientAnimator.Hash01(3001u, (place * 2) + i);
            float along = ((time * (0.05f + (0.04f * seed))) + seed) % 1f;
            float x = low + (along * (span - 8f));
            float y = low + (AmbientAnimator.Hash01(3002u, (place * 2) + i) * (span - 2f));
            byte shine = (byte)(MathF.Sin(along * MathF.PI) * 230f);
            Fill(batch, corner, scale, x, y, 8f, 2f, s_melt with { A = shine });
            Fill(batch, corner, scale, x + 2f, y + 2f, 6f, 2f, s_melt with { A = (byte)(shine / 2) });
        }

        float draw = AmbientAnimator.Hash01(3003u, place);
        if (draw > 0.4f)
        {
            return;
        }

        float age = ((time * 0.35f) + (draw * 17f)) % 1f;
        if (age > 0.6f)
        {
            return;
        }

        float bx = 10f + (AmbientAnimator.Hash01(3004u, place) * 10f);
        float by = 10f + (AmbientAnimator.Hash01(3005u, place) * 10f);
        if (age < 0.45f)
        {
            float half = 2f + (MathF.Floor(age / 0.15f) * 1f);
            // A dome: its shadow below, the corners off, and the light on its upper left.
            Fill(batch, corner, scale, bx - half + 1f, by + half - 1f, (half * 2f) - 1f, 2f, s_rim);
            Fill(batch, corner, scale, bx - half + 1f, by - half, (half * 2f) - 2f, half * 2f, s_melt);
            Fill(batch, corner, scale, bx - half, by - half + 1f, half * 2f, (half * 2f) - 2f, s_melt);
            Fill(batch, corner, scale, bx - half + 1f, by - half + 1f, half, half, s_bright);
        }
        else
        {
            // It breaks: four sparks thrown apart.
            float out1 = 3f + ((age - 0.45f) * 30f);
            Fill(batch, corner, scale, bx - out1, by - 1f, 2f, 2f, s_bright);
            Fill(batch, corner, scale, bx + out1, by - 1f, 2f, 2f, s_bright);
            Fill(batch, corner, scale, bx - 1f, by - out1, 2f, 2f, s_bright);
            Fill(batch, corner, scale, bx - 1f, by + out1 - 2f, 2f, 2f, s_melt);
        }
    }

    // Bands of heat on the ground along each side that lava lies against, fading away from it.
    private static void Warm(GeometryBatch batch, ChunkWorld2D world, int tx, int ty, float size, float time)
    {
        bool north = IsLava(world, tx, ty - 1);
        bool south = IsLava(world, tx, ty + 1);
        bool west = IsLava(world, tx - 1, ty);
        bool east = IsLava(world, tx + 1, ty);
        if (!(north || south || west || east) || world.Ground.PeekTile(tx, ty).IsSolid)
        {
            return;
        }

        float scale = size / 32f;
        Vector2 corner = new(tx * size, ty * size);
        float breath = 0.85f + (0.15f * MathF.Sin((time * 1.7f) + tx + ty));
        for (int band = 0; band < HeatBands; band++)
        {
            ColorRgba heat = s_warmth with { A = (byte)(150f * (HeatBands - band) / HeatBands * (HeatBands - band) / HeatBands * breath) };
            float from = band * BandWidth;
            if (north)
            {
                Fill(batch, corner, scale, 0f, from, 32f, BandWidth, heat);
            }

            if (south)
            {
                Fill(batch, corner, scale, 0f, 32f - BandWidth - from, 32f, BandWidth, heat);
            }

            if (west)
            {
                Fill(batch, corner, scale, from, 0f, BandWidth, 32f, heat);
            }

            if (east)
            {
                Fill(batch, corner, scale, 32f - BandWidth - from, 0f, BandWidth, 32f, heat);
            }
        }
    }

    // One light to a patch, at the middle of its lava and as strong as there is much of it. The patches stand where they
    // are in the world, so a light does not move with the view.
    private static void Light(
        List<PointLight> lights, ChunkWorld2D world, (int Left, int Top, int Right, int Bottom) tiles, float size, float time)
    {
        int added = 0;
        for (int py = FloorDiv(tiles.Top); py <= FloorDiv(tiles.Bottom) && added < MaxLights; py++)
        {
            for (int px = FloorDiv(tiles.Left); px <= FloorDiv(tiles.Right) && added < MaxLights; px++)
            {
                int count = 0;
                Vector2 sum = Vector2.Zero;
                for (int y = py * Patch; y < (py + 1) * Patch; y++)
                {
                    for (int x = px * Patch; x < (px + 1) * Patch; x++)
                    {
                        if (IsLava(world, x, y))
                        {
                            count++;
                            sum += new Vector2((x + 0.5f) * size, (y + 0.5f) * size);
                        }
                    }
                }

                if (count == 0)
                {
                    continue;
                }

                float breath = 0.04f * MathF.Sin((time * 1.4f) + (px * 2.1f) + (py * 1.3f));
                float strength = 0.45f + (0.35f * MathF.Min(1f, count / 12f));
                lights.Add(new PointLight(sum / count, LightSpan, s_light, strength + breath, Coreless: true));
                added++;
            }
        }
    }

    private static void Fill(GeometryBatch batch, Vector2 corner, float scale, float x, float y, float width, float height, ColorRgba color) =>
        batch.FillRectangle(new RectangleF(corner.X + (x * scale), corner.Y + (y * scale), width * scale, height * scale), color);

    private static int FloorDiv(int tile) => (int)MathF.Floor(tile / (float)Patch);
}
