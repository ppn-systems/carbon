// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Numerics;
using Carbon.Desktop.Ui.Controls.Layout;
using Carbon.Desktop.Ui.Skin;
using Carbon.Graphics.Batching.Common;
using Carbon.Graphics.Batching.Sprites;

namespace Carbon.Desktop.Hud.Activities.Rift;

/// <summary>
/// A doorway, a skull and an hourglass in the whole-pixel squares of <see cref="UiPixelGlyphs"/>, so they are as crisp as
/// the signs beside them.
/// </summary>
internal static class RiftSigns
{
    private const int Cells = UiPixelGlyphs.Cells;

    // One row per byte, bit 6 the left column.
    private static ReadOnlySpan<byte> Rows =>
    [
        0b0011100, 0b0111110, 0b1100011, 0b1100011, 0b1100101, 0b1100011, 0b1100011,
        0b0111110, 0b1111111, 0b1001001, 0b1001001, 0b1110111, 0b0111110, 0b0101010,
        0b1111111, 0b0100010, 0b0010100, 0b0001000, 0b0010100, 0b0111110, 0b1111111,
    ];

    /// <summary>Draws the sign centred on <paramref name="center"/> in a skin pass, <paramref name="grow"/> times its size.</summary>
    public static void Draw(SpriteBatch spriteBatch, NineSliceUiSkin skin, RiftSign sign, Vector2 center, ColorRgba color, int grow)
    {
        float pixelScale = skin.PixelScale;
        float unit = UiPixelGlyphs.Unit(pixelScale) * grow;
        float x = MathF.Round((center.X - (unit * Cells * 0.5f)) * pixelScale) / pixelScale;
        float y = MathF.Round((center.Y - (unit * Cells * 0.5f)) * pixelScale) / pixelScale;
        ReadOnlySpan<byte> rows = Rows.Slice((int)sign * Cells, Cells);
        for (int row = 0; row < Cells; row++)
        {
            for (int column = 0; column < Cells; column++)
            {
                if ((rows[row] & (1 << (Cells - 1 - column))) != 0)
                {
                    skin.DrawFill(spriteBatch, new RectangleF(x + (column * unit), y + (row * unit), unit, unit), color);
                }
            }
        }
    }
}
