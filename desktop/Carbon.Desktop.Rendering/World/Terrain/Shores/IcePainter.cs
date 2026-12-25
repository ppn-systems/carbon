// Copyright (c) 2026 PPN Systems. All rights reserved.

using System.Numerics;
using Carbon.Graphics.Batching.Common;

namespace Carbon.Desktop.Rendering.World.Terrain.Shores;

/// <summary>Cracks in the ice rim and a floe now and then, lit from the upper left.</summary>
internal static class IcePainter
{
    private static readonly ColorRgba s_crack = new(0x8F, 0xB4, 0xCE, 255);
    private static readonly ColorRgba s_snow = new(0xEE, 0xF3, 0xF8, 255);
    private static readonly ColorRgba s_ice = new(0xBF, 0xD9, 0xEA, 255);
    private static readonly ColorRgba s_under = new(0x6D, 0x97, 0xB8, 255);

    public static void Paint(in ShoreBrush brush, in ShoreEdgeRecord record)
    {
        ShoreRandom random = new(record.Seed ^ 0x1CEu);
        if (random.Chance(60))
        {
            int along = random.Next(2, 15);
            int depth = random.Next(1, 2);
            int step = random.Chance(50) ? 1 : -1;
            Vector2 at = brush.At(along, depth);
            for (int i = 0; i < 3; i++)
            {
                brush.Fill(at, i * step, i, 1, 1, s_crack);
            }

            brush.Fill(at, 3 * step, 2, 2, 1, s_crack);
        }

        if (!random.Chance(28))
        {
            return;
        }

        Vector2 floe = brush.At(random.Next(3, 15), random.Next(7, 11));
        int width = random.Next(4, 7);
        brush.Fill(floe, 1, 3, width - 1, 1, s_under);
        brush.Fill(floe, 1, 0, width - 2, 1, s_snow);
        brush.Fill(floe, 0, 1, width, 1, s_snow);
        brush.Fill(floe, 0, 2, width, 1, s_ice);
        brush.Fill(floe, width - 1, 2, 1, 1, s_under);
    }
}
