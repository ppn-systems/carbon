// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Numerics;
using Carbon.Desktop.Rendering.World.Terrain.Cliffs;
using Carbon.Desktop.Rendering.World.Terrain.Shores.Edges;
using Carbon.Graphics.Batching.Common;

namespace Carbon.Desktop.Rendering.World.Terrain.Shores.Painters;

/// <summary>
/// A rock shore: here and there a ledge piece with a lit top and a dark side, in the colours of the biome's cliffs, and
/// stones in the water before it with the wash white about them.
/// </summary>
internal static class RockShorePainter
{
    private static readonly ColorRgba s_wash = new(0xE4, 0xF6, 0xF8, 225);
    private static readonly ColorRgba s_washFaint = new(0xE4, 0xF6, 0xF8, 120);
    private static readonly ColorRgba s_sun = new(0xFF, 0xE6, 0xC4, 255);

    public static void Paint(in ShoreBrush brush, in ShoreEdgeRecord record, in CliffRock rock)
    {
        GroundEdge edge = record.Edge;
        if (!ShoreStones.Gathers(in edge))
        {
            return;
        }

        Ledge(in brush, in record, in rock);

        Span<ShoreStone> stones = stackalloc ShoreStone[ShoreStones.Most];
        int count = ShoreStones.Layout(in edge, record.Seed, stones);
        for (int i = 0; i < count; i++)
        {
            ShoreStone stone = stones[i];
            Vector2 at = brush.At(stone.Along, stone.Out);
            brush.Fill(at, -1, stone.Height - 1, 1, 1, s_wash);
            brush.Fill(at, stone.Width, stone.Height - 1, 1, 1, s_wash);
            brush.Fill(at, 0, stone.Height, stone.Width, 1, s_wash);
            brush.Fill(at, 1, stone.Height + 1, stone.Width - 1, 1, s_washFaint);
            CliffStonePainter.Stone(in brush, at, stone.Width, stone.Height, in rock);
        }
    }

    private static void Ledge(in ShoreBrush brush, in ShoreEdgeRecord record, in CliffRock rock)
    {
        ShoreRandom random = new(record.Seed ^ 0x1EDu);
        int length = random.Next(9, 14);
        int along = random.Next(1, Math.Max(1, (int)record.Edge.Pixels - length - 1));
        int side = record.Edge.IsShaded ? 3 : 2;

        // A bright rim along the far side of the top, the top over it, then the side that drops into the water and the
        // end that looks east.
        ColorRgba rim = ColorRgba.MixOpaque(rock.Lit, s_sun, 0.55f);
        brush.Strip(along + 1, length - 3, 1, 5, rim);
        brush.Strip(along + 3, length - 7, 1, 6, rim);
        brush.Strip(along, length, 1, 3, rock.Lit);
        brush.Strip(along + 2, length - 5, 1, 4, rock.Lit);
        brush.Strip(along, length, -1, side, rock.Seam);
        brush.Strip(along + length - 2, 2, 1, 3, rock.Seam);
    }
}
