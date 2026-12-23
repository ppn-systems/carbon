// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using Carbon.Desktop.Ui.Skin;
using Carbon.Graphics.Batching.Common;
using Carbon.Graphics.Batching.Geometry;

namespace Carbon.Desktop.Hud.PlayerTrade;

/// <summary>Draws <see cref="PlayerTradeGlyph"/> icons as outlined 9 × 9 pixel art.</summary>
public static class PlayerTradeGlyphs
{
    // '.' empty, '#' body, '+' highlight.
    private static readonly string[][] s_glyphs =
    [
        [ // Trade
            "...#.....",
            "..##.....",
            ".#######.",
            "..##.....",
            "...#.#...",
            ".....##..",
            ".#######.",
            ".....##..",
            ".....#...",
        ],
        [ // Lock
            "...###...",
            "..#...#..",
            "..#...#..",
            ".#######.",
            ".###+###.",
            ".###+###.",
            ".#######.",
            ".#######.",
            ".........",
        ],
        [ // Check
            ".........",
            ".......##",
            "......##.",
            ".....##..",
            "##..##...",
            ".####....",
            "..##.....",
            ".........",
            ".........",
        ],
        [ // Cross
            ".........",
            ".##...##.",
            "..##.##..",
            "...###...",
            "...###...",
            "..##.##..",
            ".##...##.",
            ".........",
            ".........",
        ],
        [ // Whisper
            ".#######.",
            "#########",
            "##+#+#+##",
            "#########",
            ".#######.",
            "..##.....",
            ".##......",
            ".........",
            ".........",
        ],
        [ // Friend
            "..###....",
            ".#####...",
            ".#####.#.",
            "..###.###",
            ".......#.",
            ".#####...",
            "#######..",
            "#######..",
            ".........",
        ],
        [ // Guild
            "#########",
            "#+++#+++#",
            "#+++#+++#",
            "#########",
            "#+++#+++#",
            ".#++#++#.",
            "..#+#+#..",
            "...###...",
            "....#....",
        ],
        [ // Coin
            "..#####..",
            ".##+++##.",
            "##+###+##",
            "##+#####.",
            "##+#####.",
            "##+###+##",
            ".##+++##.",
            "..#####..",
            ".........",
        ],
        [ // Unlock
            "...###...",
            "..#...#..",
            "......#..",
            ".#######.",
            ".###+###.",
            ".###+###.",
            ".#######.",
            ".#######.",
            ".........",
        ],
        [ // Duel
            "+#.....#+",
            ".##...##.",
            "..##.##..",
            "...###...",
            "...###...",
            "#.##.##.#",
            ".##...##.",
            ".##...##.",
            "#.......#",
        ],
        [ // Party
            ".##...##.",
            "####.####",
            ".##...##.",
            ".........",
            "###...###",
            "####.####",
            "####+####",
            "####.####",
            ".........",
        ],
    ];

    /// <summary>Draws <paramref name="glyph"/> centred in <paramref name="rect"/>, outlined in dark.</summary>
    /// <param name="batch">Geometry batch.</param>
    /// <param name="glyph">The icon.</param>
    /// <param name="rect">Box to centre it in.</param>
    /// <param name="color">Body colour.</param>
    /// <param name="highlight">Highlight colour (the '+' cells).</param>
    public static void Draw(GeometryBatch batch, PlayerTradeGlyph glyph, RectangleF rect, ColorRgba color, ColorRgba highlight)
    {
        ArgumentNullException.ThrowIfNull(batch);
        string[] rows = s_glyphs[(int)glyph];
        float cell = MathF.Max(1f, MathF.Floor(MathF.Min(rect.Width, rect.Height) / (rows.Length + 1)));
        float x0 = MathF.Floor(rect.X + ((rect.Width - (rows[0].Length * cell)) * 0.5f));
        float y0 = MathF.Floor(rect.Y + ((rect.Height - (rows.Length * cell)) * 0.5f));
        for (int pass = 0; pass < 2; pass++)
        {
            float grow = pass == 0 ? MathF.Max(1f, MathF.Floor(cell * 0.5f)) : 0f;
            for (int r = 0; r < rows.Length; r++)
            {
                string line = rows[r];
                for (int c = 0; c < line.Length; c++)
                {
                    char px = line[c];
                    if (px == '.')
                    {
                        continue;
                    }

                    ColorRgba fill = pass == 0 ? UiPalette.TextOutline : px == '+' ? highlight : color;
                    batch.FillRectangle(new RectangleF(x0 + (c * cell) - grow, y0 + (r * cell) - grow, cell + (2f * grow), cell + (2f * grow)), fill);
                }
            }
        }
    }
}
