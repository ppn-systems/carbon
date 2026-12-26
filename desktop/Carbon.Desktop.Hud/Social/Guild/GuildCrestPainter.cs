// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Numerics;
using Carbon.Desktop.Ui.Skin;
using Carbon.Graphics.Batching.Common;
using Carbon.Graphics.Batching.Sprites;

namespace Carbon.Desktop.Hud.Social.Guild;

/// <summary>Draws a crest as squares in a skin pass: a shield lit from the upper left, dark around, its device on it.</summary>
internal static class GuildCrestPainter
{
    public const int Columns = 22;
    public const int Rows = 24;

    /// <summary>The side of a square at full size, in canvas units.</summary>
    public const float Cell = 2f;

    public const float Width = Columns * Cell;
    public const float Height = Rows * Cell;

    private const int DeviceColumn = 5;
    private const int DeviceRow = 5;
    private const int DeviceColumns = 12;
    private const int DeviceRows = 11;

    private static readonly ColorRgba s_around = new(15, 23, 42, 255);
    private static readonly ColorRgba s_device = new(232, 195, 106, 255);
    private static readonly ColorRgba s_deviceShade = new(176, 128, 52, 255);

    // Field, its lit edge and its edge in shadow.
    private static readonly (ColorRgba Face, ColorRgba Lit, ColorRgba Shade)[] s_fields =
    [
        (new(122, 46, 52, 255), new(166, 72, 74, 255), new(86, 30, 40, 255)),
        (new(38, 72, 118, 255), new(62, 106, 160, 255), new(26, 48, 84, 255)),
        (new(44, 96, 70, 255), new(70, 134, 96, 255), new(30, 66, 52, 255)),
        (new(82, 56, 112, 255), new(116, 84, 152, 255), new(58, 38, 82, 255)),
        (new(30, 90, 98, 255), new(50, 128, 134, 255), new(20, 62, 72, 255)),
        (new(108, 76, 44, 255), new(150, 110, 66, 255), new(76, 52, 32, 255)),
    ];

    // How far each row of the shield stands in from its widest.
    private static ReadOnlySpan<byte> Inset => [1, 0, 0, 0, 0, 0, 0, 0, 0, 0, 0, 0, 0, 0, 1, 1, 2, 2, 3, 4, 5, 6, 8, 9];

    // Two bit rows to a device, bit 11 the left column: its lit face, then its side in shadow.
    private static ReadOnlySpan<ushort> Lit =>
    [
        // Crown
        0b000000000000, 0b100001100000, 0b110001100000, 0b111011100000,
        0b111111110000, 0b111111111000, 0b111111111000, 0b011111110000,
        0b000000000000, 0b011111110000, 0b000000000000,
        // Flame
        0b000001000000, 0b000011000000, 0b000011100000, 0b000111100000,
        0b001111110000, 0b011111111000, 0b011110011000, 0b011100001000,
        0b011100000000, 0b001110000000, 0b000111000000,
        // Tower
        0b011011110000, 0b011011110000, 0b011111110000, 0b001111110000,
        0b001111110000, 0b001110010000, 0b001110010000, 0b001111110000,
        0b001100000000, 0b011100000000, 0b111100000000,
        // Leaf
        0b000000011111, 0b000001111111, 0b000111111101, 0b001111111011,
        0b011111110111, 0b011111101110, 0b011111011100, 0b011110110000,
        0b001101000000, 0b000000000000, 0b000000000000,
    ];

    private static ReadOnlySpan<ushort> Shade =>
    [
        // Crown
        0b000000000000, 0b000000000001, 0b000000000011, 0b000000010111,
        0b000000001111, 0b000000000111, 0b000000000111, 0b000000001110,
        0b000000000000, 0b000000001110, 0b000000000000,
        // Flame
        0b000000000000, 0b000000000000, 0b000000000000, 0b000000010000,
        0b000000001010, 0b000000000110, 0b000000000110, 0b000000000110,
        0b000000001110, 0b000000011100, 0b000000111000,
        // Tower
        0b000000000110, 0b000000000110, 0b000000001110, 0b000000001100,
        0b000000001100, 0b000000001100, 0b000000001100, 0b000000001100,
        0b000000001100, 0b000000001110, 0b000000001111,
        // Leaf
        0b000000000000, 0b000000000000, 0b000000000010, 0b000000000100,
        0b000000001000, 0b000000010000, 0b000000100010, 0b000001001100,
        0b000010111000, 0b001111000000, 0b011000000000,
    ];

    /// <summary>Draws <paramref name="crest"/> from <paramref name="topLeft"/>, <paramref name="cell"/> units a square.</summary>
    public static void Draw(SpriteBatch spriteBatch, NineSliceUiSkin skin, GuildCrest crest, Vector2 topLeft, float cell = Cell)
    {
        ArgumentNullException.ThrowIfNull(skin);
        float pixelScale = skin.PixelScale;

        // Edges land on screen pixels one by one, so the crest keeps its size at any scale; a square is never under a pixel.
        float step = MathF.Max(cell, 1f / pixelScale);
        for (int row = 0; row < Rows; row++)
        {
            float top = Snap(topLeft.Y + (row * step), pixelScale);
            float bottom = Snap(topLeft.Y + ((row + 1) * step), pixelScale);
            int column = 0;
            while (column < Columns)
            {
                if (!TryGetColor(crest, column, row, out ColorRgba color))
                {
                    column++;
                    continue;
                }

                int start = column;
                while (++column < Columns && TryGetColor(crest, column, row, out ColorRgba next) && next == color)
                {
                }

                // One fill for each run of one colour.
                float left = Snap(topLeft.X + (start * step), pixelScale);
                float right = Snap(topLeft.X + (column * step), pixelScale);
                skin.DrawFill(spriteBatch, new RectangleF(left, top, right - left, bottom - top), color);
            }
        }
    }

    private static float Snap(float at, float pixelScale) => MathF.Round(at * pixelScale) / pixelScale;

    private static bool IsShield(int column, int row) =>
        row is >= 0 and < Rows && column >= Inset[row] && column < Columns - Inset[row];

    private static bool IsAround(int column, int row) =>
        !IsShield(column - 1, row) || !IsShield(column + 1, row) || !IsShield(column, row - 1) || !IsShield(column, row + 1);

    private static bool TryGetColor(GuildCrest crest, int column, int row, out ColorRgba color)
    {
        if (!IsShield(column, row))
        {
            color = default;
            return false;
        }

        (ColorRgba face, ColorRgba lit, ColorRgba shade) = s_fields[crest.Field];
        int u = column - DeviceColumn;
        int v = row - DeviceRow;
        bool onDevice = u is >= 0 and < DeviceColumns && v is >= 0 and < DeviceRows;
        int at = onDevice ? ((int)crest.Device * DeviceRows) + v : 0;
        int bit = onDevice ? 1 << (DeviceColumns - 1 - u) : 0;
        color = IsAround(column, row) ? s_around
            : (Lit[at] & bit) != 0 ? s_device
            : (Shade[at] & bit) != 0 ? s_deviceShade
            : IsAround(column - 1, row) || IsAround(column, row - 1) ? lit
            : IsAround(column + 1, row) || IsAround(column, row + 1) ? shade
            : face;
        return true;
    }
}
