// Copyright (c) 2026 PPN Systems. All rights reserved.

using System.Numerics;
using Carbon.Graphics.Batching.Common;
using Carbon.Graphics.Batching.Geometry;

namespace Carbon.Desktop.Hud.Common.Labels;

/// <summary>The medal of an achievement, 24 units of square pixels lit from the upper left.</summary>
internal static class AchievementMedal
{
    public const float Size = 24f;

    private const float Cell = 2f;

    // o outline, b brass, l lit rim, d shaded rim, G the star's lit half, g its shaded half, r ribbon, s ribbon shade
    private static readonly string[] s_rows =
    [
        ".orro..orso.",
        "..orsoorso..",
        "...oooooo...",
        "..ollllbbo..",
        ".olbbGgbbdo.",
        "olbbbGgbbbdo",
        "olGGGGggggdo",
        "olbGGGgggbdo",
        "olbbGGggbbdo",
        ".obGGbbggdo.",
        "..obbbbbdo..",
        "...oooooo...",
    ];

    /// <summary>Draws the medal with its upper left corner at <paramref name="at"/>.</summary>
    public static void Draw(GeometryBatch batch, Vector2 at, float opacity)
    {
        for (int row = 0; row < s_rows.Length; row++)
        {
            string line = s_rows[row];
            for (int column = 0; column < line.Length;)
            {
                char ink = line[column];
                int end = column + 1;
                while (end < line.Length && line[end] == ink)
                {
                    end++;
                }

                if (ink != '.')
                {
                    batch.FillRectangle(
                        new RectangleF(at.X + (column * Cell), at.Y + (row * Cell), (end - column) * Cell, Cell),
                        Colour(ink).WithAlphaFactor(opacity));
                }

                column = end;
            }
        }
    }

    private static ColorRgba Colour(char ink) => ink switch
    {
        'l' => new ColorRgba(255, 240, 196),
        'b' => new ColorRgba(236, 214, 160),
        'd' => new ColorRgba(160, 124, 86),
        'G' => new ColorRgba(228, 154, 32),
        'g' => new ColorRgba(188, 114, 24),
        'r' => new ColorRgba(188, 76, 82),
        's' => new ColorRgba(112, 42, 66),
        _ => new ColorRgba(15, 23, 42),
    };
}
