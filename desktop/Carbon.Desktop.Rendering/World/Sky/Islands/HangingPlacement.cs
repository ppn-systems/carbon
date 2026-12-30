// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Collections.Generic;
using Carbon.Desktop.Rendering.Cells;
using Carbon.Maps.Biomes;

namespace Carbon.Desktop.Rendering.World.Sky.Islands;

/// <summary>
/// What hangs and floats under a rim, in groups: vines under meadows, roots under sand, crystals under snow, and at
/// some crags a loose stone or two below the point.
/// </summary>
internal static class HangingPlacement
{
    private const int GroupEvery = 27;

    /// <summary>Adds what belongs to world column <paramref name="column"/>, whose lip stands in row <paramref name="lip"/>.</summary>
    public static void Add(List<Hanging> hangings, int column, int lip, in RockColumn rock, BiomeKind biome)
    {
        ArgumentNullException.ThrowIfNull(hangings);
        int group = (int)MathF.Floor(column / (float)GroupEvery);
        if (column == (group * GroupEvery) + CellHash.Range(group, 521, 4, GroupEvery - 8) && CellHash.Value(group, 522) < 0.6f &&
            StrandOf(biome, out HangingKind strand))
        {
            int strands = CellHash.Range(group, 523, 2, 3);
            for (int i = 0; i < strands; i++)
            {
                int length = CellHash.Range(group + (i * 17), 524, 9, 24) - (i * 3);
                hangings.Add(new Hanging(strand, column + (i * 3) - (i == 2 ? 8 : 0), lip + 1, length, group + i));
            }
        }

        RockShape.Crag(column, out float fromMiddle, out _);
        int crag = (int)MathF.Floor(column / (float)RockShape.CragEvery);
        if ((int)MathF.Floor(fromMiddle) == 2 && rock.Depth > rock.Second && CellHash.Value(crag, 525) < 0.75f)
        {
            int side = CellHash.Range(crag, 526, 4, 6);
            int y = lip + rock.Depth + CellHash.Range(crag, 527, 4, 7);
            hangings.Add(new Hanging(HangingKind.Stone, column + CellHash.Range(crag, 528, -5, 3), y, side, crag));
            if (CellHash.Value(crag, 529) < 0.6f)
            {
                hangings.Add(new Hanging(HangingKind.Stone, column + CellHash.Range(crag, 530, 6, 11), y - 5, side - 2, crag + 1));
            }
        }
    }

    private static bool StrandOf(BiomeKind biome, out HangingKind kind)
    {
        kind = biome == BiomeKind.BlossomWoods ? HangingKind.BlossomVine : biome == BiomeKind.LushPlains ? HangingKind.Vine : HangingKind.Root;
        return biome is BiomeKind.BlossomWoods or BiomeKind.LushPlains or BiomeKind.BeachSand;
    }
}
