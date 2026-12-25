// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Numerics;
using Carbon.Graphics.Batching.Common;

namespace Carbon.Desktop.Rendering.Effects.Skills;

/// <summary>Paints a <see cref="CastFlash"/>: a star of seven cells across at the hand, in the colour of the skill.</summary>
internal static class CastFlashPainter
{
    public static void Paint(ref PixelSurface surface, Vector2 hand, ColorRgba colour, bool reduceFlashes)
    {
        byte alpha = reduceFlashes ? (byte)128 : (byte)255;
        ColorRgba skill = colour.WithAlpha(alpha);
        ColorRgba core = new((byte)((colour.R + 510) / 3), (byte)((colour.G + 510) / 3), (byte)((colour.B + 510) / 3), alpha);
        int x = (int)MathF.Round(hand.X / surface.Cell);
        int y = (int)MathF.Round(hand.Y / surface.Cell);

        // Four arms of two cells, a cell at each corner, and the white heart.
        surface.Fill(x - 3, y, 2, 1, skill);
        surface.Fill(x + 2, y, 2, 1, skill);
        surface.Fill(x, y - 3, 1, 2, skill);
        surface.Fill(x, y + 2, 1, 2, skill);
        surface.Fill(x - 2, y - 2, 1, 1, skill);
        surface.Fill(x + 2, y - 2, 1, 1, skill);
        surface.Fill(x - 2, y + 2, 1, 1, skill);
        surface.Fill(x + 2, y + 2, 1, 1, skill);
        surface.Fill(x - 1, y - 1, 3, 3, core);
    }
}
