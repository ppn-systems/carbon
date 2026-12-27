// Copyright (c) 2026 PPN Systems. All rights reserved.

using Carbon.Graphics.Batching.Common;

namespace Carbon.Desktop.Rendering.World.Terrain.Underground;

/// <summary>A stone warden standing in a niche of the crypt wall, hands on the hilt of a sword set point down.</summary>
internal static class WardenPainter
{
    private static readonly ColorRgba s_niche = new(0x14, 0x14, 0x24);
    private static readonly ColorRgba s_stone = new(0x7C, 0x81, 0x99);
    private static readonly ColorRgba s_lit = new(0xAE, 0xB3, 0xCB);
    private static readonly ColorRgba s_shade = new(0x4C, 0x4F, 0x68);
    private static readonly ColorRgba s_eyes = new(0x5F, 0xD8, 0xC4);

    /// <summary>Paints what of the warden of this column lies on the canvas.</summary>
    /// <param name="canvas">The tile.</param>
    /// <param name="tileY">The row of rock whose face the niche is in.</param>
    public static void Paint(in TileCanvas canvas, int tileY)
    {
        float x = canvas.Left;
        float y = ((tileY + 1) * TileCanvas.Side) - RockPainter.Tall;
        Box(in canvas, x + 4.5f, y + 3f, 22.5f, 36f, s_niche);
        Box(in canvas, x + 7.5f, y + 1.5f, 16.5f, 1.5f, s_niche);
        Box(in canvas, x + 12f, y + 6f, 9f, 9f, s_stone);
        Box(in canvas, x + 10.5f, y + 6f, 12f, 3f, s_lit);
        Box(in canvas, x + 13.5f, y + 10.5f, 1.5f, 1.5f, s_eyes);
        Box(in canvas, x + 18f, y + 10.5f, 1.5f, 1.5f, s_eyes);
        Box(in canvas, x + 7.5f, y + 15f, 18f, 4.5f, s_lit);
        Box(in canvas, x + 9f, y + 19.5f, 15f, 16.5f, s_stone);
        Box(in canvas, x + 19.5f, y + 19.5f, 4.5f, 16.5f, s_shade);
        Box(in canvas, x + 12f, y + 19.5f, 9f, 3f, s_shade);
        Box(in canvas, x + 15f, y + 21f, 3f, 15f, s_lit);
        Box(in canvas, x + 12f, y + 24f, 9f, 1.5f, s_lit);
        Box(in canvas, x + 6f, y + 36f, 21f, 3f, s_shade);
        Box(in canvas, x + 6f, y + 36f, 21f, 1.5f, s_lit);
    }

    private static void Box(in TileCanvas canvas, float x, float y, float width, float height, ColorRgba color) =>
        canvas.Fill(x, y, x + width, y + height, color);
}
