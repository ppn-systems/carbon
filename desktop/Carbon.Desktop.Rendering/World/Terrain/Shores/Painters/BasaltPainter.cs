// Copyright (c) 2026 PPN Systems. All rights reserved.

using System.Numerics;
using Carbon.Desktop.Rendering.World.Terrain.Shores.Edges;
using Carbon.Graphics.Batching.Common;

namespace Carbon.Desktop.Rendering.World.Terrain.Shores.Painters;

/// <summary>Lit crust on the basalt rim and, rarely, a cluster of ember cracks.</summary>
internal static class BasaltPainter
{
    private static readonly ColorRgba s_under = new(0x17, 0x14, 0x1C, 255);
    private static readonly ColorRgba s_ember = new(0xFF, 0x7A, 0x2E, 255);
    private static readonly ColorRgba s_emberDim = new(0xB0, 0x44, 0x22, 255);

    public static void Paint(in ShoreBrush brush, in ShoreEdgeRecord record)
    {
        ShoreRandom random = new(record.Seed ^ 0xBA5u);
        if (random.Chance(65))
        {
            for (int i = random.Next(1, 3); i > 0; i--)
            {
                Vector2 at = brush.At(random.Next(1, 17), -random.Next(1, 6));
                int width = random.Next(3, 5);
                brush.Fill(at, 1, 0, width - 1, 1, ShoreStyles.LitCrust);
                brush.Fill(at, 0, 1, width, 1, ShoreStyles.LitCrust);
                brush.Fill(at, 1, 2, width, 1, s_under);
            }
        }

        if (!random.Chance(16))
        {
            return;
        }

        Vector2 crack = brush.At(random.Next(3, 12), -random.Next(2, 5));
        brush.Fill(crack, 0, 0, 2, 1, s_emberDim);
        brush.Fill(crack, 2, 1, 2, 1, s_ember);
        brush.Fill(crack, 4, 0, 1, 1, s_ember);
        brush.Fill(crack, 5, -1, 2, 1, s_emberDim);
        brush.Fill(crack, 3, 3, 2, 1, s_emberDim);
    }
}
