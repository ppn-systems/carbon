// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using Carbon.Desktop.Rendering.Cells;
using Carbon.Maps.Biomes;

namespace Carbon.Desktop.Rendering.World.Sky.Islands;

/// <summary>Paints the rock and the overhanging lip of one column of a rim on a raster.</summary>
internal static class RockRaster
{
    /// <summary>How many art pixels the lip starts above the edge of the land.</summary>
    public const int LipAbove = 2;

    private const float LitTo = 0.3f;
    private const float ShadedFrom = 0.64f;

    /// <summary>
    /// Paints column <paramref name="x"/> of the raster, whose lip stands in row <paramref name="lip"/>, for world
    /// column <paramref name="column"/>. <paramref name="westBottom"/> and <paramref name="eastBottom"/> are the rows
    /// the columns beside it reach, so its open sides are outlined.
    /// </summary>
    public static void Column(ToneRaster raster, int x, int lip, int column, in RockColumn rock, int limit, int westBottom, int eastBottom)
    {
        int bottom = Math.Min(lip + rock.Depth, limit);
        for (int y = lip; y < bottom; y++)
        {
            raster.Set(x, y, y >= westBottom || y >= eastBottom ? RockTone.Outline : ToneAt(column, y - lip, in rock));
        }

        raster.Set(x, bottom, bottom < limit ? RockTone.Outline : (byte)0);
    }

    /// <summary>Paints the lip over column <paramref name="x"/>: grass, snow or stone hanging over the edge.</summary>
    public static void Lip(ToneRaster raster, int x, int lip, int column, BiomeKind biome)
    {
        byte material = biome is BiomeKind.LushPlains or BiomeKind.BlossomWoods or BiomeKind.AncientForest ? RockTone.Grass
            : biome is BiomeKind.AlpinePeaks or BiomeKind.FrozenTundra ? RockTone.Snow
            : RockTone.Stone;

        // Tufts hang in groups, with a bare edge between them.
        int group = (int)MathF.Floor(column / 13f);
        int hang = CellHash.Value(group, 511) < 0.62f ? CellHash.Range(column / 2, 512, 0, 4) : CellHash.Range(column / 3, 513, 0, 1);
        hang = material == RockTone.Stone ? hang / 3 : hang;
        int rise = CellHash.Range(column / 4, 514, 0, 1);
        for (int y = lip - LipAbove + rise; y < lip + 1 + hang; y++)
        {
            byte value = y < lip - 1 ? (byte)0 : y < lip + 1 + (hang / 2) ? (byte)1 : (byte)2;
            raster.Set(x, y, (byte)(material + value));
        }

        raster.Set(x, lip + 1 + hang, RockTone.Outline);
    }

    private static byte ToneAt(int column, int below, in RockColumn rock)
    {
        // Under the lip and under the step above, the rock stands in that one's shadow.
        if (below < 3)
        {
            return RockTone.Shade;
        }

        bool upper = below < rock.First;
        float across = upper ? rock.AcrossFirst : below < rock.Second ? rock.AcrossSecond : rock.AcrossThird;
        int step = upper ? 0 : below < rock.Second ? rock.First : rock.Second;
        if (!upper && below < step + 1)
        {
            return RockTone.Outline;
        }

        across += (CellNoise.At((below / 6) + (column / 11 * 5), 2, 515) - 0.5f) * 0.18f;
        byte value = across < LitTo ? (byte)0 : across > ShadedFrom ? (byte)2 : (byte)1;
        if (!upper && below < step + 3)
        {
            value = 2;
        }

        // Broken strata: short dark cracks at a height of their own in each stretch.
        int stretch = column / 7;
        if (below == 5 + CellHash.Range(stretch, 516, 0, 9) && CellHash.Value(stretch, 517) < 0.55f && value != 2)
        {
            return upper ? RockTone.Shade : RockTone.DeepShade;
        }

        return (byte)((upper ? RockTone.Light : RockTone.DeepLight) + value);
    }
}
