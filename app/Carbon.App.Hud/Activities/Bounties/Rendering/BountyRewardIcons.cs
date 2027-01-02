// Copyright (c) 2026 PPN Systems. All rights reserved.

using System.Numerics;
using Carbon.Graphics.Batching.Common;
using Carbon.Graphics.Batching.Geometry;

namespace Carbon.App.Hud.Activities.Bounties.Rendering;

/// <summary>What a contract may pay, as icons of twenty units: a coin, a diamond, a lucky wheel ticket, an hourglass.</summary>
internal static class BountyRewardIcons
{
    public const float Side = 20f;

    private const float Cell = 2f;

    private static readonly string[] s_coin =
    [
        "   ####   ", " ##oooo## ", " #oo##oo# ", "#oo#..#oo#", "#o#.oo.##.", "#o#.oo.##.", "#oo#..##..", " #oo###.. ", " ##....## ", "   ....   ",
    ];

    private static readonly string[] s_diamond =
    [
        "          ", "  oooooo  ", " oo####.. ", "oooooooooo", " o##oo##. ", "  o#oo#.  ", "   o##.   ", "    ..    ", "          ", "          ",
    ];

    private static readonly string[] s_ticket =
    [
        "          ", "          ", "oooooooooo", "o##.##.##o", " #..oo..# ", " #.oooo.# ", "o#..oo..#o", "oooooooooo", "          ", "          ",
    ];

    private static readonly string[] s_hourglass =
    [
        " ######## ", "  #oooo#  ", "  #oooo#  ", "   #oo#   ", "    ##    ", "    ##    ", "   #..#   ", "  #.oo.#  ", "  #oooo#  ", " ######## ",
    ];

    public static void Coin(GeometryBatch batch, Vector2 center, bool dimmed) =>
        Draw(batch, s_coin, center, dimmed, new(232, 178, 56, 255), new(255, 226, 128, 255), new(150, 104, 30, 255));

    public static void Diamond(GeometryBatch batch, Vector2 center, bool dimmed) =>
        Draw(batch, s_diamond, center, dimmed, new(92, 190, 240, 255), new(196, 236, 255, 255), new(48, 112, 170, 255));

    public static void Ticket(GeometryBatch batch, Vector2 center, bool dimmed) =>
        Draw(batch, s_ticket, center, dimmed, new(186, 58, 52, 255), new(245, 176, 66, 255), new(253, 224, 112, 255));

    public static void Hourglass(GeometryBatch batch, Vector2 center, bool dimmed) =>
        Draw(batch, s_hourglass, center, dimmed, new(170, 132, 88, 255), new(240, 212, 140, 255), new(120, 176, 200, 255));

    private static void Draw(GeometryBatch batch, string[] rows, Vector2 center, bool dimmed, ColorRgba color, ColorRgba light, ColorRgba shade)
    {
        if (dimmed)
        {
            color = color.WithAlpha(90);
            light = light.WithAlpha(90);
            shade = shade.WithAlpha(90);
        }

        BountyCellArt.Draw(batch, rows, center, Cell, color, light, shade);
    }
}
