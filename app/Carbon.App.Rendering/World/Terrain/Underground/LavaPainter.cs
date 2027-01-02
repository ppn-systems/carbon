// Copyright (c) 2026 PPN Systems. All rights reserved.

using Carbon.App.Rendering.Atmospherics;
using Carbon.Graphics.Batching.Common;

namespace Carbon.App.Rendering.World.Terrain.Underground;

/// <summary>Molten rock: a bright bed under plates of dark crust, the same wherever a tile is baked from.</summary>
internal static class LavaPainter
{
    private const float Plate = 8f;
    private const uint CrustSalt = 53u;

    private static readonly ColorRgba s_bed = new(0xE2, 0x5A, 0x14, 255);
    private static readonly ColorRgba s_bright = new(0xFF, 0xB4, 0x3C, 255);
    private static readonly ColorRgba s_crust = new(0x4A, 0x18, 0x10, 255);

    /// <summary>Paints the lava tile of <paramref name="canvas"/>.</summary>
    public static void Paint(in TileCanvas canvas)
    {
        canvas.Local(0f, 0f, TileCanvas.Side, TileCanvas.Side, s_bed);
        for (int row = 0; row < 4; row++)
        {
            for (int column = 0; column < 4; column++)
            {
                float share = AmbientAnimator.Hash01(CrustSalt, (((canvas.TileY * 4) + row) * 7919) + (canvas.TileX * 4) + column);
                if (share < 0.34f)
                {
                    canvas.Local(column * Plate, row * Plate, Plate - 1f, Plate - 1f, s_crust);
                }
                else if (share > 0.9f)
                {
                    canvas.Local((column * Plate) + 2f, (row * Plate) + 2f, Plate - 4f, Plate - 4f, s_bright);
                }
            }
        }
    }
}
