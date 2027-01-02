// Copyright (c) 2026 PPN Systems. All rights reserved.

using Carbon.App.Rendering.Cells;
using Carbon.Graphics.Batching.Common;
using Carbon.Maps.Biomes;

namespace Carbon.App.Rendering.World.Terrain.Underground;

/// <summary>
/// What is only just seen far off in the dark of the rock: the teeth of a roof hanging over nothing and, by the land, the
/// specks of far caps, the edge of a far crystal or a far seam of fire. Only where the rock lies two tiles and more from
/// any floor, and faint, so that the near stays near.
/// </summary>
internal static class FarRockPainter
{
    private const uint Salt = 97u;

    private static readonly ColorRgba s_tooth = new(0x2A, 0x30, 0x48, 0x70);
    private static readonly ColorRgba s_toothLit = new(0x48, 0x50, 0x70, 0x60);
    private static readonly ColorRgba s_farCap = new(0x50, 0xE0, 0xC8, 0x50);
    private static readonly ColorRgba s_farCapCore = new(0x9C, 0xFF, 0xE8, 0x80);
    private static readonly ColorRgba s_farCrystal = new(0x8C, 0x70, 0xD8, 0x48);
    private static readonly ColorRgba s_farCrystalLit = new(0xC8, 0xB4, 0xFF, 0x68);
    private static readonly ColorRgba s_farFire = new(0xB0, 0x30, 0x08, 0x60);
    private static readonly ColorRgba s_farFireLit = new(0xFF, 0x80, 0x20, 0x70);
    private static readonly ColorRgba s_farWater = new(0x50, 0x68, 0x98, 0x40);

    /// <summary>Paints what shows far off on the rock tile of <paramref name="canvas"/>.</summary>
    public static void Paint(in TileCanvas canvas, in RockNeighbourhood around, BiomeKind land)
    {
        if (around.Depth() < 2 || !around.Rock(0, 1))
        {
            return;
        }

        uint draw = CellHash.Of(canvas.TileX, canvas.TileY, Salt);
        if (draw % 5u == 0u)
        {
            Teeth(in canvas, draw >> 8);
        }

        if ((draw >> 4) % 11u != 0u)
        {
            return;
        }

        float x = 3f + ((draw >> 12) % 7u * 3f);
        float y = 6f + ((draw >> 16) % 6u * 3f);
        switch (land)
        {
            case BiomeKind.GlowcapForest:
                canvas.Local(x, y, 4.5f, 1.5f, s_farCap);
                canvas.Local(x + 1.5f, y + 1.5f, 1.5f, 3f, s_farCap);
                canvas.Local(x + 1.5f, y, 1.5f, 1.5f, s_farCapCore);
                canvas.Local(x + 9f, y + 4.5f, 1.5f, 1.5f, s_farCap);
                break;
            case BiomeKind.CrystalForest:
                for (int i = 0; i < 4; i++)
                {
                    canvas.Local(x + (i * 1.5f), y + 9f - (i * 3f), 3f, 3f, s_farCrystal);
                }

                canvas.Local(x + 4.5f, y, 1.5f, 3f, s_farCrystalLit);
                break;
            case BiomeKind.SeaOfFire:
                canvas.Local(x, y, 4.5f, 1.5f, s_farFire);
                canvas.Local(x + 4.5f, y + 1.5f, 3f, 3f, s_farFire);
                canvas.Local(x + 7.5f, y + 4.5f, 4.5f, 1.5f, s_farFire);
                canvas.Local(x + 4.5f, y + 1.5f, 1.5f, 1.5f, s_farFireLit);
                break;
            default:
                canvas.Local(x, y, 12f, 1.5f, s_farWater);
                canvas.Local(x + 4.5f, y + 4.5f, 6f, 1.5f, s_farWater);
                break;
        }
    }

    // Two or three stone teeth hanging from a roof further off.
    private static void Teeth(in TileCanvas canvas, uint draw)
    {
        for (int i = 0; i < 3; i++)
        {
            uint tooth = draw >> (i * 6);
            float x = (i * 10.5f) + (tooth % 3u * 1.5f);
            float length = 6f + ((tooth >> 2) % 5u * 3f);
            canvas.Local(x, 0f, 7.5f, length * 0.5f, s_tooth);
            canvas.Local(x + 1.5f, length * 0.5f, 4.5f, length * 0.3f, s_tooth);
            canvas.Local(x + 3f, length * 0.8f, 1.5f, length * 0.4f, s_tooth);
            canvas.Local(x, 0f, 1.5f, length * 0.5f, s_toothLit);
        }
    }
}
