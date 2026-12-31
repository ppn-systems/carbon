// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Collections.Generic;
using Carbon.Desktop.Rendering.Cells;
using Carbon.Desktop.Rendering.World.Sky.Islands;

namespace Carbon.Desktop.Rendering.World.Sky.Clouds;

/// <summary>
/// The banks of clouds of the town's sky, made of the flight's clusters: a few clouds that stand on flat bases close
/// together. Found once for each depth and variant.
/// </summary>
internal sealed class CloudBankShapes
{
    public const int Depths = 3;
    public const int Variants = 5;

    // The size of a cluster at each depth, far to near.
    private static readonly int[] s_sizes = [4, 8, 13];

    private readonly CellSprite[] _banks = new CellSprite[Depths * Variants];

    public CloudBankShapes()
    {
        ToneRaster raster = new();
        List<CellRun> runs = [];
        for (int depth = 0; depth < Depths; depth++)
        {
            for (int variant = 0; variant < Variants; variant++)
            {
                _banks[(depth * Variants) + variant] = Make(raster, runs, s_sizes[depth], (depth * Variants) + variant);
            }
        }
    }

    public CellSprite At(int depth, int variant) => _banks[(depth * Variants) + variant];

    private static CellSprite Make(ToneRaster raster, List<CellRun> runs, int size, int seed)
    {
        int width = size * 18;
        int height = size * 6;
        raster.Clear(width, height);
        int clusters = 2 + CellHash.Range(seed, 201, 0, 2);
        for (int i = 0; i < clusters; i++)
        {
            // The middle cluster is the largest; the others lean on it, their bases a little lower.
            int part = i == 0 ? size : Math.Max(2, size * CellHash.Range(seed + (i * 31), 202, 50, 75) / 100);
            int side = i == 0 ? 0 : ((i & 1) == 0 ? -1 : 1) * size * CellHash.Range(seed + (i * 31), 203, 36, 52) / 10;
            int x = (width / 2) + side;
            int floor = height - 2 - (i == 0 ? size / 3 : CellHash.Range(seed + i, 204, 0, size / 4));
            CloudCluster.Paint(raster, x, floor, part, ((seed + i) & 1) != 0, ToneRaster.Ink(1), ToneRaster.Ink(2), ToneRaster.Ink(3));
        }

        runs.Clear();
        raster.Extract(runs, 0, 0);
        return new CellSprite([.. runs], width, height);
    }
}
