// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using Carbon.Contracts.Social.GuildWars;
using Carbon.Desktop.Rendering.World.Actors;
using Carbon.Graphics.Batching.Common;
using Carbon.Graphics.Batching.Geometry;

namespace Carbon.Desktop.Rendering.World.Arenas;

/// <summary>
/// The cloth on a war flag's pole. Its shape says who holds the flag before its colour does: a square is ours, a
/// swallowtail theirs, and a bare knot nobody's.
/// </summary>
internal static class FlagCloth
{
    public const int Length = 16;
    public const int Depth = 11;

    private const int Notch = 7;

    private static readonly ColorRgba s_outline = new(20, 24, 36, 255);

    /// <summary>
    /// Gets the rows <paramref name="column"/> columns from the pole takes, as top and bottom (exclusive) of one or two
    /// spans; false when the holder flies no cloth.
    /// </summary>
    public static bool Rows(GuildWarFlagOwner owner, int column, out int top, out int bottom, out int split)
    {
        top = 0;
        bottom = Depth;
        split = 0;
        if (owner == GuildWarFlagOwner.Neutral || column < 0 || column >= Length)
        {
            return false;
        }

        // The swallowtail is cut back to a notch from the free end.
        if (owner == GuildWarFlagOwner.Enemy && column >= Length - Notch)
        {
            split = Math.Min((Depth - 1) / 2, column - (Length - Notch) + 1);
        }

        return true;
    }

    /// <summary>Paints the cloth.</summary>
    /// <param name="batch">World geometry.</param>
    /// <param name="px">Art pixel.</param>
    /// <param name="x">Column next to the pole.</param>
    /// <param name="y">Row of the cloth's top.</param>
    /// <param name="owner">Who holds the flag.</param>
    /// <param name="time">Animation time, or 0 to hang still.</param>
    /// <param name="wind">Wind strength.</param>
    /// <param name="alpha">Opacity.</param>
    public static void Draw(GeometryBatch batch, float px, int x, int y, GuildWarFlagOwner owner, float time, float wind, float alpha)
    {
        if (owner == GuildWarFlagOwner.Neutral)
        {
            return;
        }

        (ColorRgba light, ColorRgba mid, ColorRgba dark) = owner == GuildWarFlagOwner.Own
            ? (new ColorRgba(150, 200, 255, 255), new ColorRgba(96, 165, 250, 255), new ColorRgba(52, 96, 168, 255))
            : (new ColorRgba(228, 120, 110, 255), new ColorRgba(188, 76, 82, 255), new ColorRgba(122, 44, 62, 255));
        light = light.WithAlphaFactor(alpha);
        mid = mid.WithAlphaFactor(alpha);
        dark = dark.WithAlphaFactor(alpha);
        ColorRgba outline = s_outline.WithAlphaFactor(alpha);
        for (int column = 0; column < Length; column++)
        {
            _ = Rows(owner, column, out int top, out int bottom, out int split);
            // The wave grows from the pole to the free end and never moves more than two art pixels.
            float reach = 2f * column / Length * Math.Clamp(wind, 0f, 1f);
            int wave = time > 0f ? (int)MathF.Round(MathF.Sin((time * 4.2f) - (column * 0.55f)) * reach) : 0;
            bool lee = time > 0f && MathF.Cos((time * 4.2f) - (column * 0.55f)) < -0.35f;
            int at = x + column;
            int row = y + wave;
            if (split == 0)
            {
                Strip(batch, px, at, row + top, row + bottom, light, lee ? dark : mid, dark, outline);
            }
            else
            {
                int half = (Depth / 2) - split;
                Strip(batch, px, at, row, row + half + 1, light, lee ? dark : mid, dark, outline);
                Strip(batch, px, at, row + Depth - half - 1, row + Depth, mid, lee ? dark : mid, dark, outline);
            }

            if (column == Length - 1)
            {
                PixelGround.Block(batch, px, at + 1, row, 1, split == 0 ? Depth : (Depth / 2) - split + 1, outline);
                if (split != 0)
                {
                    int half = (Depth / 2) - split;
                    PixelGround.Block(batch, px, at + 1, row + Depth - half - 1, 1, half + 1, outline);
                }
            }
        }
    }

    private static void Strip(
        GeometryBatch batch, float px, int column, int top, int bottom, ColorRgba light, ColorRgba mid, ColorRgba dark, ColorRgba outline)
    {
        int rows = bottom - top;
        PixelGround.Block(batch, px, column, top - 1, 1, 1, outline);
        PixelGround.Block(batch, px, column, bottom, 1, 1, outline);
        int lit = Math.Max(1, rows / 3);
        int shaded = Math.Max(1, rows / 4);
        PixelGround.Block(batch, px, column, top, 1, lit, light);
        PixelGround.Block(batch, px, column, top + lit, 1, Math.Max(0, rows - lit - shaded), mid);
        PixelGround.Block(batch, px, column, bottom - shaded, 1, shaded, dark);
    }
}
