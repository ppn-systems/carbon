// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using Carbon.Desktop.Rendering.Cells;
using Carbon.Desktop.Rendering.World.Sky.Islands;
using Carbon.Maps.Biomes;

namespace Carbon.Desktop.Rendering.World.Sky.Motes;

/// <summary>Paints the crystals that point down from the rock under snow, a few together.</summary>
internal static class CrystalRaster
{
    private const int GroupEvery = 31;

    public static void Column(ToneRaster raster, int x, int lip, int column, in RockColumn rock, BiomeKind biome)
    {
        if (biome is not (BiomeKind.AlpinePeaks or BiomeKind.FrozenTundra))
        {
            return;
        }

        int group = (int)MathF.Floor(column / (float)GroupEvery);
        if (CellHash.Value(group, 531) > 0.55f)
        {
            return;
        }

        int from = column - (group * GroupEvery) - 8;
        if (from is < 0 or >= 9)
        {
            return;
        }

        // Three shards side by side, each three cells wide and pointed.
        int shard = from / 3;
        int within = from % 3;
        int length = CellHash.Range((group * 3) + shard, 532, 5, 10) - (within == 1 ? 0 : 2);
        int top = lip + Math.Max(4, rock.First - 4);
        for (int i = 0; i < length; i++)
        {
            raster.Set(x, top + i, within == 0 ? RockTone.CrystalLight : RockTone.CrystalShade);
        }

        raster.Set(x, top + length, RockTone.Outline);
    }
}
