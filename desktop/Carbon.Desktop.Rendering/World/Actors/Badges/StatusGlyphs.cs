// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Numerics;
using Carbon.Desktop.Rendering.Common;
using Carbon.Desktop.Rendering.Effects;
using Carbon.Desktop.Rendering.Feedback;
using Carbon.Graphics.Batching.Common;
using Carbon.Graphics.Batching.Geometry;

namespace Carbon.Desktop.Rendering.World.Actors.Badges;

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
    private static readonly ColorRgba s_flameBase = ElementInks.Of(Element.Fire).Rim;
    private static readonly ColorRgba s_bubbleRing = ElementInks.Of(Element.Venom).Middle;
    private static readonly ColorRgba s_blade = new(226, 232, 240);
    private static readonly ColorRgba s_guard = new(230, 184, 74);

    // The cells beside the broken blade, covered by as few blocks as hold them.
    private static readonly (int Column, int Row, int Columns, int Rows)[] s_bladeOutline =
    [
        (-1, -4, 3, 1), (-1, 0, 3, 1), (0, -5, 1, 3), (0, -3, 6, 1), (0, -1, 1, 3), (1, -4, 1, 5), (1, -3, 4, 3), (3, -4, 2, 5),
        (3, 0, 3, 1), (4, -5, 1, 7), (4, -5, 8, 1), (5, -6, 3, 2), (6, -7, 1, 4), (9, -6, 2, 3), (9, -6, 3, 2), (10, -7, 1, 4),
    ];

    // A glyph that is coming or going: one cell of its colour in the outline.
    public static void Bud(GeometryBatch batch, float px, Vector2 at, ColorRgba colour)
    {
        (int x, int y) = Cell(at, px);
        PixelGround.Block(batch, px, x - 1, y - 1, 3, 3, s_outline);
        PixelGround.Block(batch, px, x, y, 1, 1, colour);
    }

    private static (int Column, int Row) Cell(Vector2 at, float px) => ((int)MathF.Round(at.X / px), (int)MathF.Round(at.Y / px));

    // A teardrop 3 cells wide and 5 high: a red base rounded below, orange above it and one yellow tip. In the second
    // frame the neck and the tip lick to one side. The outline stands only below and beside it.
    public static void Flame(GeometryBatch batch, float px, Vector2 at, bool leanLeft)
    {
        (int x, int y) = Cell(at, px);
        int lick = leanLeft ? x - 1 : x;
        PixelGround.Block(batch, px, x - 2, y - 2, 5, 2, s_outline);
        PixelGround.Block(batch, px, x - 1, y, 3, 1, s_outline);
        PixelGround.Block(batch, px, x, y + 1, 1, 1, s_outline);
        PixelGround.Block(batch, px, x - 1, y - 1, 3, 1, s_flameBase);
        PixelGround.Block(batch, px, x, y, 1, 1, s_flameBase);
        PixelGround.Block(batch, px, x - 1, y - 2, 3, 1, FlameBody);
        PixelGround.Block(batch, px, x, y - 1, 1, 1, FlameBody);
        PixelGround.Block(batch, px, lick, y - 3, 1, 1, FlameBody);
        PixelGround.Block(batch, px, lick, y - 4, 1, 1, s_flameHeart);
    }

    // A round bubble with nothing in its middle, lit at the upper left, so what is behind shows through.
    public static void Bubble(GeometryBatch batch, float px, Vector2 at)
    {
        (int x, int y) = Cell(at, px);
        PixelGround.Block(batch, px, x - 1, y - 3, 2, 1, s_outline);
        PixelGround.Block(batch, px, x - 1, y + 2, 2, 1, s_outline);
        PixelGround.Block(batch, px, x - 3, y - 1, 1, 2, s_outline);
        PixelGround.Block(batch, px, x + 2, y - 1, 1, 2, s_outline);
        PixelGround.Block(batch, px, x - 1, y - 2, 2, 1, s_bubbleRing);
        PixelGround.Block(batch, px, x - 1, y + 1, 2, 1, s_bubbleRing);
        PixelGround.Block(batch, px, x - 2, y - 1, 1, 2, s_bubbleRing);
        PixelGround.Block(batch, px, x + 1, y - 1, 1, 2, s_bubbleRing);
        PixelGround.Block(batch, px, x - 1, y - 1, 1, 1, BubbleInk);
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

    // A blade at 45 degrees, snapped: grip and gold guard, a stump that ends in a jagged step, and its point slid off a
    // cell down and to the right.
    public static void BrokenBlade(GeometryBatch batch, float px, Vector2 at)
    {
        (int x, int y) = Cell(at, px);
        foreach ((int column, int row, int columns, int rows) in s_bladeOutline)
        {
            PixelGround.Block(batch, px, x + column, y + row, columns, rows, s_outline);
        }

        for (int i = 0; i < 2; i++)
        {
            PixelGround.Block(batch, px, x + i, y - i, 1, 1, Hilt);
        }

        for (int i = 0; i < 5; i++)
        {
            PixelGround.Block(batch, px, x + i, y - 4 + i, 1, 1, s_guard);
        }

        for (int i = 0; i < 4; i++)
        {
            PixelGround.Block(batch, px, x + 3 + i, y - 3 - i, 1, 1, s_blade);
        }

        for (int i = 0; i < 3; i++)
        {
            PixelGround.Block(batch, px, x + 4 + i, y - 3 - i, 1, 1, Smoke);
        }

        PixelGround.Block(batch, px, x + 9, y - 5, 2, 1, s_blade);
        PixelGround.Block(batch, px, x + 10, y - 6, 1, 1, s_blade);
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
