// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Numerics;
using Carbon.Contracts.Social.GuildWars;
using Carbon.Desktop.Rendering.World.Actors;
using Carbon.Graphics.Batching.Common;
using Carbon.Graphics.Batching.Geometry;

namespace Carbon.Desktop.Rendering.World.Arenas;

/// <summary>A war flag's pole, its knot when nobody holds it and the cloth hung on it.</summary>
internal static class WarFlagPainter
{
    public const int PoleHeight = 36;

    private static readonly ColorRgba s_outline = new(20, 24, 36, 255);
    private static readonly ColorRgba s_woodLight = new(176, 130, 82, 255);
    private static readonly ColorRgba s_woodDark = new(104, 72, 46, 255);
    private static readonly ColorRgba s_brass = new(224, 202, 152, 255);
    private static readonly ColorRgba s_stone = new(108, 116, 134, 255);
    private static readonly ColorRgba s_stoneLight = new(152, 163, 180, 255);
    private static readonly ColorRgba s_knot = new(152, 163, 180, 255);
    private static readonly ColorRgba s_shadow = new(18, 22, 40, 110);

    /// <summary>Paints the flag whose foot stands at <paramref name="foot"/>.</summary>
    /// <param name="batch">World geometry.</param>
    /// <param name="foot">Where the pole stands.</param>
    /// <param name="owner">Whose cloth flies.</param>
    /// <param name="hoisted">How high the cloth is on the pole, 0 (foot) to 1 (top).</param>
    /// <param name="time">Animation time, or 0 to hang still.</param>
    /// <param name="wind">Wind strength.</param>
    public static void Draw(GeometryBatch batch, Vector2 foot, GuildWarFlagOwner owner, float hoisted, float time, float wind)
    {
        float px = PixelGround.Pixel(batch);
        int x = (int)MathF.Floor(foot.X / px);
        int y = (int)MathF.Floor(foot.Y / px);

        // Shadow down and to the right, then the stone the pole stands in.
        PixelGround.Block(batch, px, x - 2, y, 14, 1, s_shadow);
        PixelGround.Block(batch, px, x, y + 1, 12, 2, s_shadow);
        PixelGround.Block(batch, px, x - 5, y - 4, 10, 5, s_outline);
        PixelGround.Block(batch, px, x - 4, y - 3, 8, 3, s_stone);
        PixelGround.Block(batch, px, x - 4, y - 3, 5, 1, s_stoneLight);

        int top = y - PoleHeight;
        PixelGround.Block(batch, px, x - 2, top - 1, 4, PoleHeight - 2, s_outline);
        PixelGround.Block(batch, px, x - 1, top, 1, PoleHeight - 3, s_woodLight);
        PixelGround.Block(batch, px, x, top, 1, PoleHeight - 3, s_woodDark);
        PixelGround.Block(batch, px, x - 2, top - 4, 4, 4, s_outline);
        PixelGround.Block(batch, px, x - 1, top - 3, 2, 2, s_brass);

        if (owner == GuildWarFlagOwner.Neutral)
        {
            Knot(batch, px, x, top + 5);
            return;
        }

        int lowest = y - FlagCloth.Depth - 4;
        int height = (int)MathF.Round(lowest + ((top + 1 - lowest) * Math.Clamp(hoisted, 0f, 1f)));
        FlagCloth.Draw(batch, px, x + 2, height, owner, time, wind, alpha: 1f);
    }

    // A cord wound round the pole with two short ends: nobody has tied a flag here.
    private static void Knot(GeometryBatch batch, float px, int x, int y)
    {
        PixelGround.Block(batch, px, x - 3, y - 1, 6, 5, s_outline);
        PixelGround.Block(batch, px, x - 2, y, 4, 3, s_knot);
        PixelGround.Block(batch, px, x - 2, y + 1, 4, 1, s_woodDark);
        PixelGround.Block(batch, px, x + 2, y + 3, 3, 4, s_outline);
        PixelGround.Block(batch, px, x + 3, y + 3, 1, 3, s_knot);
        PixelGround.Block(batch, px, x - 5, y + 3, 3, 3, s_outline);
        PixelGround.Block(batch, px, x - 4, y + 3, 1, 2, s_knot);
    }
}
