// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Numerics;
using Carbon.Desktop.Rendering.World.Terrain.Cliffs;
using Carbon.Graphics.Batching.Common;

namespace Carbon.Desktop.Rendering.World.Terrain.Shores;

/// <summary>A broken ledge in the colours of the biome's cliffs, with groups of stones on it and in the water.</summary>
internal static class RockShorePainter
{
    private static readonly ColorRgba s_wash = new(0xC8, 0xEC, 0xF0, 150);

    public static void Paint(in ShoreBrush brush, in ShoreEdgeRecord record, in CliffRock rock)
    {
        ShoreRandom random = new(record.Seed ^ 0x1EDu);
        GroundEdge edge = record.Edge;
        bool shaded = edge.IsShaded;
        for (float along = random.Next(0, 4); along < edge.Pixels - 3f;)
        {
            int length = random.Next(6, 12);
            int depth = random.Next(2, 3);
            brush.Strip(along, length, 1, depth + 1, rock.Base);
            brush.Strip(along + 1, length - 2, 1, 1, shaded ? rock.Seam : rock.Lit);
            brush.Strip(along, length - 1, -1, shaded ? 2 : 1, rock.Seam);
            along += length + random.Next(2, 6);
        }

        Span<ShoreStone> stones = stackalloc ShoreStone[ShoreStones.Most];
        int count = ShoreStones.Layout(record.Seed, stones);
        for (int i = 0; i < count; i++)
        {
            ShoreStone stone = stones[i];
            Vector2 at = brush.At(stone.Along, stone.Out);
            if (stone.Out > 0)
            {
                brush.Fill(at, -1, stone.Height - 1, stone.Width + 2, 1, s_wash);
            }

            CliffStonePainter.Stone(in brush, at, stone.Width, stone.Height, in rock);
        }
    }
}
