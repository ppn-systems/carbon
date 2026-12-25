// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Collections.Generic;
using Carbon.Desktop.Rendering.Cells;

namespace Carbon.Desktop.Rendering.World.Sky;

/// <summary>
/// The land one came from, seen from high up: a coast, a river through its meadows and a wood. Four tones: 1 ground,
/// 2 its shade, 3 shore, 4 water.
/// </summary>
internal sealed class FarLandShapes
{
    private const int Wide = 126;
    private const int High = 70;

    private const byte Ground = 1;
    private const byte Shade = 2;
    private const byte Shore = 3;
    private const byte Water = 4;

    private readonly CellSprite[] _shapes;

    public FarLandShapes()
    {
        ToneRaster raster = new();
        List<CellRun> runs = [];
        _shapes = [Make(raster, runs, Coast), Make(raster, runs, River), Make(raster, runs, Wood)];
    }

    public int Count => _shapes.Length;

    public CellSprite At(int index) => _shapes[index];

    private static CellSprite Make(ToneRaster raster, List<CellRun> runs, Action<ToneRaster> paint)
    {
        raster.Clear(Wide, High);
        paint(raster);
        runs.Clear();
        raster.Extract(runs, 0, 0);
        return new CellSprite([.. runs], Wide, High);
    }

    // An island with a ragged coast: shallows, a strip of sand, ground with groves.
    private static void Coast(ToneRaster raster)
    {
        Patch(raster, Water, 0, 1.0f, 301);
        Patch(raster, Shore, 0, 0.88f, 301);
        Patch(raster, Ground, 0, 0.80f, 301);
        Groves(raster, 302, 14, 0.5f);
    }

    private static void River(ToneRaster raster)
    {
        Patch(raster, Ground, 0, 0.92f, 311);
        for (int x = 6; x < Wide - 6; x++)
        {
            int y = (High / 2) + (int)(12f * MathF.Sin(x * 0.083f)) + (int)(9f * CellNoise.At(x, 15, 312)) - 5;
            for (int d = -3; d <= 3; d++)
            {
                if (raster.At(x, y + d) != 0)
                {
                    raster.Set(x, y + d, d is -3 or 3 ? Shore : Water);
                }
            }
        }

        Groves(raster, 313, 10, 0.7f);
    }

    private static void Wood(ToneRaster raster)
    {
        Patch(raster, Ground, 0, 0.78f, 321);
        Groves(raster, 322, 46, 0.62f);
    }

    // A ragged ellipse.
    private static void Patch(ToneRaster raster, byte tone, int lift, float size, int seed)
    {
        for (int y = 0; y < High; y++)
        {
            float dy = (y - (High / 2) + lift) / ((High / 2) - 2f);
            for (int x = 0; x < Wide; x++)
            {
                float dx = (x - (Wide / 2)) / ((Wide / 2) - 2f);
                float edge = size - 0.34f + (0.34f * CellNoise.At(x + (y * 2), 11, seed)) + (0.12f * CellNoise.At(x - (y * 3), 5, seed + 1));
                if ((dx * dx) + (dy * dy) < edge * edge)
                {
                    raster.Set(x, y, tone);
                }
            }
        }
    }

    // Round crowns in clumps, only on ground.
    private static void Groves(ToneRaster raster, int seed, int crowns, float spread)
    {
        for (int i = 0; i < crowns; i++)
        {
            int clump = i / 7;
            int cx = (Wide / 2) + (int)((CellHash.Value(clump, seed) - 0.5f) * Wide * spread) + CellHash.Range(i, seed, -7, 7);
            int cy = (High / 2) + (int)((CellHash.Value(clump, seed + 1) - 0.5f) * High * spread) + CellHash.Range(i, seed + 1, -4, 4);
            int r = CellHash.Range(i, seed + 2, 1, 3);
            for (int dy = -r; dy <= r; dy++)
            {
                int half = CellCanvasShapes.HalfWidth(dy, r, r);
                for (int dx = -half; dx <= half; dx++)
                {
                    if (raster.At(cx + dx, cy + dy) is Ground or Shade)
                    {
                        raster.Set(cx + dx, cy + dy, Shade);
                    }
                }
            }
        }
    }
}
