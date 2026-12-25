// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Numerics;
using Carbon.Desktop.Rendering.World.Actors;
using Carbon.Graphics.Batching.Common;
using Carbon.Graphics.Batching.Geometry;

namespace Carbon.Desktop.Rendering.World.Fishing;

/// <summary>The float, five cells by seven: ember above cream, inside one cell of outline, cut where the water covers it.</summary>
internal static class FishingFloatPainter
{
    /// <summary>The cells of the float above its point on the water.</summary>
    public const int Above = 4;

    private const int Height = 7;

    private static readonly ColorRgba s_outline = new(20, 24, 36, 255);
    private static readonly ColorRgba s_ember = new(214, 122, 62, 255);
    private static readonly ColorRgba s_lit = new(242, 168, 107, 255);
    private static readonly ColorRgba s_cream = new(224, 202, 152, 255);
    private static readonly ColorRgba s_pale = new(236, 240, 245, 255);

    /// <summary>Draws the float over <paramref name="point"/>, <paramref name="under"/> cells sunk.</summary>
    public static void Draw(GeometryBatch batch, Vector2 point, int under, bool afloat)
    {
        float px = PixelGround.Pixel(batch);
        int x = (int)MathF.Round(point.X / px) - 2;
        int y = (int)MathF.Round(point.Y / px) - Above + under;
        // In the water nothing shows below the line it floats at; in the air the whole float does.
        int rows = afloat ? Height - under - 1 : Height;
        for (int row = 0; row < rows; row++)
        {
            bool cap = row is 0 or Height - 1;
            PixelGround.Block(batch, px, x + (cap ? 1 : 0), y + row, cap ? 3 : 5, 1, s_outline);
            if (cap)
            {
                continue;
            }

            ColorRgba body = row <= 3 ? s_ember : s_cream;
            PixelGround.Block(batch, px, x + 1, y + row, 3, 1, body);
            if (row is 1 or 2)
            {
                PixelGround.Block(batch, px, x + 1, y + row, 1, 1, row == 1 ? s_pale : s_lit);
            }
        }
    }
}
