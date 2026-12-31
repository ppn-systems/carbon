// Copyright (c) 2026 PPN Systems. All rights reserved.

using Carbon.Desktop.Rendering.Common;
using Carbon.Graphics.Batching.Common;

namespace Carbon.Desktop.Rendering.World.Structures.Bakers;

/// <summary>Bakes the fallen stones of a ruin, a different scatter on every tile.</summary>
internal static class RubbleBaker
{
    private static readonly ColorRgba s_stone = new(122, 125, 136, 255);
    private static readonly ColorRgba s_stoneAlt = new(104, 107, 118, 255);
    private static readonly ColorRgba s_light = new(170, 173, 182, 255);
    private static readonly ColorRgba s_shade = new(30, 30, 40, 90);

    public static void Bake(in StructureSurface t, int wtx, int wty, float x, float y, float u)
    {
        int count = 3 + (int)(TileVariation.TileHash(wtx, wty) % 5u);
        for (int i = 0; i < count; i++)
        {
            uint part = TileVariation.TileHash((wtx * 31) + i, (wty * 17) - i);
            float px = x + (part % 25u * u);
            float py = y + ((part >> 8) % 26u * u);
            float size = (3f + ((part >> 16) % 7u)) * u;
            t.Rect(px, py + (size * 0.7f), size + u, 2f * u, s_shade);
            t.Rect(px, py, size, size * 0.75f, (part & 1u) == 0u ? s_stone : s_stoneAlt);
            t.Rect(px, py, size, u, s_light);
        }
    }
}
