// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Numerics;
using Carbon.Desktop.Ui.Skin;
using Carbon.Graphics.Batching.Common;
using Carbon.Graphics.Batching.Sprites;

namespace Carbon.Desktop.Ui.Controls.Layout;

/// <summary>
/// Signs made of whole-pixel squares on a 7x7 grid, so a tick or an arrow is as crisp as the world. They replace typed
/// characters like "[x]", "^" and "-&gt;".
/// </summary>
internal static class UiPixelGlyphs
{
    public const int Cells = 7;

    private const float UnitPerScale = 1.33f;

    // One row per byte, bit 6 the left column.
    private static ReadOnlySpan<byte> Rows =>
    [
        0b0000000, 0b0000001, 0b0000011, 0b1000110, 0b1101100, 0b0111000, 0b0010000,
        0b0000000, 0b0000000, 0b0000000, 0b1111111, 0b0000000, 0b0000000, 0b0000000,
        0b0001000, 0b0001000, 0b0001000, 0b1111111, 0b0001000, 0b0001000, 0b0001000,
        0b0001000, 0b0011100, 0b0111110, 0b1111111, 0b0011100, 0b0011100, 0b0011100,
        0b0011100, 0b0011100, 0b0011100, 0b1111111, 0b0111110, 0b0011100, 0b0001000,
        0b0001000, 0b0011000, 0b0111111, 0b1111111, 0b0111111, 0b0011000, 0b0001000,
        0b0001000, 0b0001100, 0b1111110, 0b1111111, 0b1111110, 0b0001100, 0b0001000,
        0b1000001, 0b0100010, 0b0010100, 0b0001000, 0b0010100, 0b0100010, 0b1000001,
        0b0111000, 0b1000100, 0b1000100, 0b1000100, 0b0111100, 0b0000110, 0b0000011,
        0b0011100, 0b0111110, 0b1101111, 0b1101111, 0b1101111, 0b0111110, 0b0011100,
        0b0000000, 0b0011100, 0b0111110, 0b1111111, 0b0111110, 0b0011100, 0b0001000,
        0b0001000, 0b0001000, 0b0111110, 0b1111111, 0b0111110, 0b0111110, 0b1100011,
        0b0000000, 0b1001001, 0b1101011, 0b1111111, 0b1111111, 0b0111110, 0b0000000,
        0b0001000, 0b0010100, 0b0100010, 0b0001000, 0b0010100, 0b0100010, 0b0000000,
        0b1111110, 0b1111111, 0b1111110, 0b1000000, 0b1000000, 0b1000000, 0b1000000,
        0b0011100, 0b0011100, 0b0001000, 0b0111110, 0b1111111, 0b1111111, 0b0000000,
        0b0001000, 0b0001100, 0b0011100, 0b0111110, 0b1110111, 0b1100011, 0b0111110,
        0b0000000, 0b1110111, 0b1001001, 0b1001001, 0b1001001, 0b1111111, 0b0001000,
        0b0001000, 0b0001000, 0b0101010, 0b0011100, 0b1001001, 0b1000001, 0b1111111,
        0b1111010, 0b0000010, 0b1110010, 0b0000010, 0b1100111, 0b0000010, 0b1000000,
    ];

    /// <summary>Gets the side of one square in canvas units: a whole number of screen pixels.</summary>
    public static float Unit(float pixelScale) => MathF.Max(1f, MathF.Round(UnitPerScale * pixelScale)) / pixelScale;

    /// <summary>Gets the side of a whole sign in canvas units.</summary>
    public static float Side(float pixelScale) => Unit(pixelScale) * Cells;

    /// <summary>Draws the sign centred on <paramref name="center"/> in a skin pass, <paramref name="grow"/> times its size.</summary>
    public static void Draw(SpriteBatch spriteBatch, NineSliceUiSkin skin, UiPixelGlyph glyph, Vector2 center, ColorRgba color, int grow = 1)
    {
        ArgumentNullException.ThrowIfNull(skin);
        float pixelScale = skin.PixelScale;
        float unit = Unit(pixelScale) * grow;
        float x = MathF.Round((center.X - (unit * Cells * 0.5f)) * pixelScale) / pixelScale;
        float y = MathF.Round((center.Y - (unit * Cells * 0.5f)) * pixelScale) / pixelScale;
        ReadOnlySpan<byte> rows = Rows.Slice((int)glyph * Cells, Cells);
        for (int row = 0; row < Cells; row++)
        {
            int bits = rows[row];
            int column = 0;
            while (column < Cells)
            {
                if ((bits & (1 << (Cells - 1 - column))) == 0)
                {
                    column++;
                    continue;
                }

                int start = column;
                while (column < Cells && (bits & (1 << (Cells - 1 - column))) != 0)
                {
                    column++;
                }

                // One fill for each run of squares.
                skin.DrawFill(spriteBatch, new RectangleF(x + (start * unit), y + (row * unit), (column - start) * unit, unit), color);
            }
        }
    }

    /// <summary>Draws <paramref name="glyph"/> in the middle of <paramref name="bounds"/>, in a skin pass.</summary>
    public static void DrawIn(SpriteBatch spriteBatch, NineSliceUiSkin skin, UiPixelGlyph glyph, in RectangleF bounds, ColorRgba color) =>
        Draw(spriteBatch, skin, glyph, new Vector2(bounds.X + (bounds.Width * 0.5f), bounds.Y + (bounds.Height * 0.5f)), color);
}
