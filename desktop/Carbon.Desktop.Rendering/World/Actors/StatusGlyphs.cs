// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Numerics;
using Carbon.Desktop.Rendering.Effects;
using Carbon.Desktop.Rendering.Feedback;
using Carbon.Graphics.Batching.Common;
using Carbon.Graphics.Batching.Geometry;

namespace Carbon.Desktop.Rendering.World.Actors;

/// <summary>
/// The shapes of the status signs, each a few art-pixel blocks in a dark outline; where they stand and how many is
/// <see cref="ActorStatusPainter"/>'s.
/// </summary>
internal static class StatusGlyphs
{
    public static readonly ColorRgba FlameBody = ElementInks.Of(Element.Fire).Middle;
    public static readonly ColorRgba BubbleInk = ElementInks.Of(Element.Venom).Core;
    public static readonly ColorRgba CrystalInk = ElementInks.Of(Element.Frost).Middle;
    public static readonly ColorRgba StarInk = new(253, 224, 71);
    public static readonly ColorRgba Hilt = new(167, 139, 250);
    public static readonly ColorRgba Smoke = new(148, 163, 184);

    private static readonly ColorRgba s_outline = new(15, 23, 42, 235);
    private static readonly ColorRgba s_flameHeart = ElementInks.Of(Element.Fire).Core;
    private static readonly ColorRgba s_flameTip = ElementInks.Of(Element.Fire).Rim;
    private static readonly ColorRgba s_blade = new(226, 232, 240);

    // A glyph that is coming or going: one cell of its colour in the outline.
    public static void Bud(GeometryBatch batch, float px, Vector2 at, ColorRgba colour)
    {
        (int x, int y) = Cell(at, px);
        PixelGround.Block(batch, px, x - 1, y - 1, 3, 3, s_outline);
        PixelGround.Block(batch, px, x, y, 1, 1, colour);
    }

    private static (int Column, int Row) Cell(Vector2 at, float px) => ((int)MathF.Round(at.X / px), (int)MathF.Round(at.Y / px));

    // 2 x 3 cells, the tip leaning to the other side in the second frame.
    public static void Flame(GeometryBatch batch, float px, Vector2 at, bool leanLeft)
    {
        (int x, int y) = Cell(at, px);
        int tip = leanLeft ? x - 1 : x;
        PixelGround.Block(batch, px, x - 2, y - 2, 4, 2, s_outline);
        PixelGround.Block(batch, px, x - 1, y - 3, 2, 4, s_outline);
        PixelGround.Block(batch, px, tip, y - 4, 1, 1, s_outline);
        PixelGround.Block(batch, px, x - 1, y - 1, 2, 1, s_flameHeart);
        PixelGround.Block(batch, px, x - 1, y - 2, 2, 1, FlameBody);
        PixelGround.Block(batch, px, tip, y - 3, 1, 1, s_flameTip);
    }

    // A hollow 3 x 3 bubble: four cells around a dark middle.
    public static void Bubble(GeometryBatch batch, float px, Vector2 at)
    {
        (int x, int y) = Cell(at, px);
        PixelGround.Block(batch, px, x - 2, y - 1, 5, 3, s_outline);
        PixelGround.Block(batch, px, x - 1, y - 2, 3, 5, s_outline);
        PixelGround.Block(batch, px, x, y - 1, 1, 3, BubbleInk);
        PixelGround.Block(batch, px, x - 1, y, 3, 1, BubbleInk);
        PixelGround.Block(batch, px, x, y, 1, 1, s_outline);
    }

    public static void Drop(GeometryBatch batch, float px, Vector2 at)
    {
        (int x, int y) = Cell(at, px);
        PixelGround.Block(batch, px, x - 1, y, 3, 2, s_outline);
        PixelGround.Block(batch, px, x, y - 1, 1, 4, s_outline);
        PixelGround.Block(batch, px, x, y, 1, 2, StatusEffectTints.Bleed);
    }

    // A shard standing on the ground, taller in one frame than the other.
    public static void Crystal(GeometryBatch batch, float px, Vector2 at, bool tall)
    {
        (int x, int y) = Cell(at, px);
        int top = tall ? 4 : 3;
        PixelGround.Block(batch, px, x - 1, y - top - 1, 3, top + 2, s_outline);
        PixelGround.Block(batch, px, x - 2, y - 3, 5, 2, s_outline);
        PixelGround.Block(batch, px, x, y - top, 1, top, CrystalInk);
        PixelGround.Block(batch, px, x - 1, y - 3, 3, 2, CrystalInk);
    }

    // A blade standing on its grip, snapped: the stump above the guard, and the point slid off it out of line.
    public static void BrokenBlade(GeometryBatch batch, float px, Vector2 at)
    {
        (int x, int y) = Cell(at, px);
        PixelGround.Block(batch, px, x - 3, y - 4, 4, 9, s_outline);
        PixelGround.Block(batch, px, x - 1, y - 9, 4, 6, s_outline);
        PixelGround.Block(batch, px, x - 4, y + 1, 6, 1, Hilt);
        PixelGround.Block(batch, px, x - 2, y - 3, 2, 4, s_blade);
        PixelGround.Block(batch, px, x, y - 8, 2, 4, s_blade);
    }

    // A band of dark across the eyes, with smoke curling off each end.
    public static void Blindfold(GeometryBatch batch, float px, Vector2 at, int frame)
    {
        (int x, int y) = Cell(at, px);
        PixelGround.Block(batch, px, x - 5, y - 1, 11, 3, s_outline);
        PixelGround.Block(batch, px, x - 6, y - 2 - frame, 2, 1, Smoke);
        PixelGround.Block(batch, px, x + 5, y - 3 + frame, 2, 1, Smoke);
    }

    public static void Star(GeometryBatch batch, float px, Vector2 at)
    {
        (int x, int y) = Cell(at, px);
        PixelGround.Block(batch, px, x - 2, y - 1, 5, 3, s_outline);
        PixelGround.Block(batch, px, x - 1, y - 2, 3, 5, s_outline);
        PixelGround.Block(batch, px, x - 1, y, 3, 1, StarInk);
        PixelGround.Block(batch, px, x, y - 1, 1, 3, StarInk);
    }
}
