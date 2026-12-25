// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using Carbon.Desktop.Rendering.Cells;
using Carbon.Graphics.Batching.Common;

namespace Carbon.Desktop.Rendering.World.Flight;

/// <summary>
/// What holds the moored balloon to the ground: its shadow, an ellipse with a hard edge that shrinks as it rises, and
/// four ropes that hang in steps from the basket to their stakes. Cell (0, 0) is the ground under the basket.
/// </summary>
internal static class BalloonMooring
{
    private const int StakeSpread = 23;
    private const int RearStakeRow = -7;
    private const int FrontStakeRow = 5;

    private static readonly ColorRgba s_shadow = new(0x12, 0x16, 0x28, 110);
    private static readonly ColorRgba s_rope = new(0xB4, 0x98, 0x74);
    private static readonly ColorRgba s_ropeShade = new(0x6E, 0x55, 0x52);
    private static readonly ColorRgba s_outline = new(0x14, 0x18, 0x24);
    private static readonly ColorRgba s_stake = new(0x9A, 0x66, 0x36);
    private static readonly ColorRgba s_stakeLight = new(0xCE, 0x9A, 0x52);

    /// <summary>Paints the shadow of a balloon that stands <paramref name="bob"/> cells above its rest.</summary>
    public static void PaintShadow(ICellCanvas canvas, int bob) => canvas.Ellipse(1, 1, 17 - bob, 5 - (bob / 2), s_shadow);

    /// <summary>Paints the two ropes behind the basket, whose foot stands <paramref name="footRow"/>.</summary>
    public static void PaintRear(ICellCanvas canvas, int footRow)
    {
        Rope(canvas, -10, footRow - 11, -StakeSpread, RearStakeRow);
        Rope(canvas, 10, footRow - 11, StakeSpread, RearStakeRow);
    }

    /// <summary>Paints the two ropes in front of the basket.</summary>
    public static void PaintFront(ICellCanvas canvas, int footRow)
    {
        Rope(canvas, -9, footRow - 9, -StakeSpread - 2, FrontStakeRow);
        Rope(canvas, 9, footRow - 9, StakeSpread + 2, FrontStakeRow);
    }

    // A slack rope: it drops faster near the basket than a straight line would, one run of cells a row.
    private static void Rope(ICellCanvas canvas, int fromX, int fromY, int toX, int toY)
    {
        int side = Math.Sign(toX - fromX);
        int width = Math.Abs(toX - fromX);
        int previous = fromY;
        for (int step = 0; step <= width; step++)
        {
            float t = step / (float)width;
            int y = fromY + (int)MathF.Round((toY - fromY) * (t + (0.72f * t * (1f - t))));
            int x = fromX + (side * step);
            int top = Math.Min(previous + 1, y);
            canvas.Fill(x, top, 1, y - top + 1, side < 0 ? s_rope : s_ropeShade);
            previous = y;
        }

        canvas.Fill(toX - 2, toY - 2, 4, 5, s_outline);
        canvas.Fill(toX - 1, toY - 1, 2, 3, s_stake);
        canvas.Fill(toX - 1, toY - 1, 1, 2, s_stakeLight);
    }
}
