// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;

namespace Carbon.Desktop.Menu.Browsing;

/// <summary>
/// Makes a land picture smaller. Each pixel is the average of the square of the land it covers, so a river does not
/// flicker in and out.
/// </summary>
internal static class LandShrink
{
    /// <summary>
    /// Returns the RGBA rows of <paramref name="source"/>, <paramref name="sourceSide"/> square, at
    /// <paramref name="side"/> square.
    /// </summary>
    public static byte[] ToSide(byte[] source, int sourceSide, int side)
    {
        byte[] result = new byte[side * side * 4];
        for (int y = 0; y < side; y++)
        {
            int top = y * sourceSide / side;
            int bottom = Math.Max(top + 1, (y + 1) * sourceSide / side);
            for (int x = 0; x < side; x++)
            {
                int left = x * sourceSide / side;
                int right = Math.Max(left + 1, (x + 1) * sourceSide / side);
                int r = 0, g = 0, b = 0, a = 0;
                for (int row = top; row < bottom; row++)
                {
                    for (int column = left; column < right; column++)
                    {
                        int at = ((row * sourceSide) + column) * 4;
                        r += source[at];
                        g += source[at + 1];
                        b += source[at + 2];
                        a += source[at + 3];
                    }
                }

                int count = (bottom - top) * (right - left);
                int into = ((y * side) + x) * 4;
                result[into] = (byte)(r / count);
                result[into + 1] = (byte)(g / count);
                result[into + 2] = (byte)(b / count);
                result[into + 3] = (byte)(a / count);
            }
        }

        return result;
    }
}
