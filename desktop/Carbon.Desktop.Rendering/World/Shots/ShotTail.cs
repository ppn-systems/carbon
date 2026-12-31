// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using Carbon.Desktop.Rendering.Effects.Skills;
using Carbon.Desktop.Rendering.World.Shots.Shapes;
using Carbon.Graphics.Batching.Common;

namespace Carbon.Desktop.Rendering.World.Shots;

/// <summary>What trails a shot: a hero's in one piece, a monster's broken into dashes, both fading behind.</summary>
internal static class ShotTail
{
    private static readonly byte[] s_alpha = [220, 150, 85];

    /// <summary>Paints the tail from <paramref name="start"/> steps behind the middle of a shot facing <paramref name="way"/>.</summary>
    public static void Paint(ref PixelSurface surface, (int X, int Y) centre, int way, int start, ColorRgba colour, ShotSize size, bool monsters, bool low)
    {
        int length = size == ShotSize.Heavy ? 12 : 9;
        length = low ? (length + 1) / 2 : length;
        (int dx, int dy) = ShotSprite.Step(way);
        // Three stretches, each thinner and fainter; a monster's leaves a gap after each.
        int stretch = (length + 2) / 3;
        for (int i = 0; i < 3; i++)
        {
            int from = start + (i * stretch);
            int run = Math.Min(stretch - (monsters ? 1 : 0), start + length - from);
            if (run <= 0)
            {
                continue;
            }

            int width = i == 2 ? 1 : i == 0 && size == ShotSize.Heavy ? 3 : 2;
            ColorRgba ink = colour.WithAlpha(s_alpha[i]);
            if (dx != 0 && dy != 0)
            {
                // A block a width of steps meets the next at its corner: a slant of blocks, in half the rectangles.
                for (int k = from; k < from + run; k += width)
                {
                    surface.Fill(centre.X - (dx * k) - (width / 2), centre.Y - (dy * k) - (width / 2), width, width, ink);
                }

                continue;
            }

            int near = from;
            int far = from + run - 1;
            int x = dx != 0 ? centre.X - Math.Max(dx * near, dx * far) : centre.X - (width / 2);
            int y = dy != 0 ? centre.Y - Math.Max(dy * near, dy * far) : centre.Y - (width / 2);
            surface.Fill(x, y, dx != 0 ? run : width, dy != 0 ? run : width, ink);
        }
    }
}
