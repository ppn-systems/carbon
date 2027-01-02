// Copyright (c) 2026 PPN Systems. All rights reserved.

using Carbon.App.Rendering.Common;
using Carbon.App.Rendering.Common.Mines;
using Carbon.Graphics.Batching.Common;

namespace Carbon.App.Rendering.World.Structures.Bakers;

/// <summary>Bakes the fallen stones of a ruin, a different scatter on every tile.</summary>
internal static class RubbleBaker
{
    private static readonly ColorRgba s_stone = new(122, 125, 136, 255);
    private static readonly ColorRgba s_stoneAlt = new(104, 107, 118, 255);
    private static readonly ColorRgba s_light = new(170, 173, 182, 255);
    private static readonly ColorRgba s_shade = new(30, 30, 40, 90);

    /// <summary>Bakes the heap of blocks of a ruin of the underworld, cut from its own stone.</summary>
    public static void Bake(in StructureSurface t, int wtx, int wty, float x, float y, float u, RuinStones stones)
    {
        // Two blocks that lie where they fell and the chips off them, each tile another way.
        uint hash = TileVariation.TileHash(wtx, wty);
        float shift = hash % 5u * 1.5f;
        Block(in t, x + ((3f + shift) * u), y + (6f * u), 15f, 10f, u, stones);
        Block(in t, x + ((15f - shift) * u), y + (17f * u), 12f, 9f, u, stones);
        Block(in t, x + ((2f + ((hash >> 8) % 4u * 1.5f)) * u), y + (21f * u), 6f, 4.5f, u, stones);
        if ((hash & 1u) != 0u)
        {
            Block(in t, x + (23f * u), y + ((4f + ((hash >> 12) % 4u * 1.5f)) * u), 6f, 4.5f, u, stones);
        }
    }

    // A tumbled block: its shade on the ground, its outline, the lit top and the face under it.
    private static void Block(in StructureSurface t, float x, float y, float w, float h, float u, RuinStones stones)
    {
        t.Rect(x + (3f * u), y + (h * u), (w + 1.5f) * u, 3f * u, s_shade);
        t.Rect(x - (1.5f * u), y - (1.5f * u), (w + 3f) * u, (h + 3f) * u, stones.Outline);
        t.Rect(x, y, w * u, h * u, stones.Shade);
        t.Rect(x, y, w * u, h * 0.55f * u, stones.Face);
        t.Rect(x, y, (w - 3f) * u, 1.5f * u, stones.Crest);
        t.Rect(x, y, 1.5f * u, h * 0.55f * u, stones.Lit);
    }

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
