// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Numerics;
using Carbon.Desktop.Rendering.World.Actors;
using Carbon.Graphics.Batching.Common;
using Carbon.Graphics.Batching.Geometry;

namespace Carbon.Desktop.Rendering.World.Arenas;

/// <summary>
/// One low stake of a duel's ring with its strip of cloth: low enough that a fighter in front of it or behind it reads
/// right although it is painted with the ground.
/// </summary>
internal static class RingStakePainter
{
    private const int Height = 7;

    private static readonly ColorRgba s_outline = new(20, 24, 36, 255);
    private static readonly ColorRgba s_light = new(176, 130, 82, 255);
    private static readonly ColorRgba s_dark = new(104, 72, 46, 255);
    private static readonly ColorRgba s_cap = new(214, 176, 120, 255);
    private static readonly ColorRgba s_cloth = new(214, 122, 62, 255);
    private static readonly ColorRgba s_clothDark = new(150, 74, 36, 255);
    private static readonly ColorRgba s_shadow = new(18, 22, 40, 110);

    /// <summary>Paints a stake whose foot stands at <paramref name="foot"/>.</summary>
    /// <param name="batch">World geometry.</param>
    /// <param name="foot">Where it stands.</param>
    /// <param name="lift">How far the cloth's end is lifted by the wind, -1, 0 or 1 art pixels.</param>
    /// <param name="alpha">Opacity.</param>
    public static void Draw(GeometryBatch batch, Vector2 foot, int lift, float alpha)
    {
        float px = PixelGround.Pixel(batch);
        int x = (int)MathF.Floor(foot.X / px);
        int y = (int)MathF.Floor(foot.Y / px);

        // Shadow down and to the right of the foot.
        PixelGround.Block(batch, px, x, y, 5, 1, s_shadow.WithAlphaFactor(alpha));
        PixelGround.Block(batch, px, x + 1, y + 1, 3, 1, s_shadow.WithAlphaFactor(alpha));

        // Outline, then the two sides of the wood and its cut top.
        PixelGround.Block(batch, px, x - 2, y - Height - 1, 4, Height + 2, s_outline.WithAlphaFactor(alpha));
        PixelGround.Block(batch, px, x - 1, y - Height, 1, Height, s_light.WithAlphaFactor(alpha));
        PixelGround.Block(batch, px, x, y - Height, 1, Height, s_dark.WithAlphaFactor(alpha));
        PixelGround.Block(batch, px, x - 1, y - Height, 2, 1, s_cap.WithAlphaFactor(alpha));

        // The strip of cloth tied under the top, blowing east.
        PixelGround.Block(batch, px, x + 1, y - Height + 1, 3, 3, s_outline.WithAlphaFactor(alpha));
        PixelGround.Block(batch, px, x + 1, y - Height + 2, 2, 1, s_cloth.WithAlphaFactor(alpha));
        PixelGround.Block(batch, px, x + 3, y - Height + 2 + lift, 2, 1, s_cloth.WithAlphaFactor(alpha));
        PixelGround.Block(batch, px, x + 3, y - Height + 3 + lift, 2, 1, s_clothDark.WithAlphaFactor(alpha));
    }
}
