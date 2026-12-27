// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Numerics;
using Carbon.Contracts.Adventures.Bounties;
using Carbon.Graphics.Batching.Common;
using Carbon.Graphics.Batching.Geometry;

namespace Carbon.Desktop.Hud.Bounties;

/// <summary>
/// The sign of a rank in cells, fourteen by fourteen: a different shape for each, so that a rank is told without its
/// colour. Wood a ring of growth, bronze a spearhead, iron a shield, silver a crescent, gold a crown, platinum a cut
/// stone, mythril a star, mythic a horned skull.
/// </summary>
internal static class BountyRankSign
{
    public const int Cells = 14;

    private static readonly string[] s_wood =
    [
        "....######....", "..##oooooo##..", ".#oo......oo#.", ".#o..####..o#.", "#o..#oooo#..o#", "#o.#o....o#.o#", "#o.#o.##.o#.o#",
        "#o.#o.##.o#.o#", "#o.#o....o#.o#", "#o..#oooo#..o#", ".#o..####..o#.", ".#oo......oo#.", "..##oooooo##..", "....######....",
    ];

    private static readonly string[] s_bronze =
    [
        "      oo      ", "     o##.     ", "    o####.    ", "   o##oo##.   ", "  o###oo###.  ", " o####oo####. ", " o####oo####. ",
        "  .###oo###.  ", "   ..#oo#..   ", "     .##.     ", "    o####.    ", "     .##.     ", "     o##.     ", "     ....     ",
    ];

    private static readonly string[] s_iron =
    [
        "oooooooooooooo", "o############.", "o##oooooooo##.", "o##o######.##.", "o##o######.##.", "o##o##oo##.##.", "o##o##oo##.##.",
        ".##o######.##.", ".###o####.###.", " .###o##.###. ", "  .###..###.  ", "   .######.   ", "    .####.    ", "      ..      ",
    ];

    private static readonly string[] s_silver =
    [
        "     oooo     ", "   oo####     ", "  o####       ", " o####        ", " o###       o ", "o####      o#o", "o###        o ",
        "o###          ", "o####         ", " o###       . ", " o####    ..#.", "  .###########", "   ..######.. ", "     ....     ",
    ];

    private static readonly string[] s_gold =
    [
        "              ", "      oo      ", "      ##      ", " o   o##.   o ", "o#.  o##.  o#.", "o##. ####. o#.", "o###o####.o##.",
        "o############.", "o##.##oo##.##.", "o##...##...##.", "o############.", "oooooooooooooo", ".............. ", "              ",
    ];

    private static readonly string[] s_platinum =
    [
        "              ", "   oooooooo   ", "  o#oo##oo#.  ", " o##oo##oo##. ", "oooooooooooooo", " o##o####.##. ", "  o#o####.#.  ",
        "  .##o##.##.  ", "   .#o##.#.   ", "    .#o.#.    ", "    .#o.#.    ", "     .##.     ", "      ..      ", "              ",
    ];

    private static readonly string[] s_mythril =
    [
        "      oo      ", "      o#      ", "     o##.     ", "     o##.     ", "   oo#oo#..   ", " oo###oo###.. ", "o#####oo#####.",
        ".#####oo#####.", " ..###oo###.. ", "   ..#oo#..   ", "     .##.     ", "     .##.     ", "      #.      ", "      ..      ",
    ];

    private static readonly string[] s_mythic =
    [
        "o            o", "o#.        o#.", "o##.      o##.", " o##oooooo##. ", "  o########.  ", " o##########. ", " o#..####..#. ",
        " o#..####..#. ", " o####..####. ", "  .###..###.  ", "   .######.   ", "   .#.##.#.   ", "   .#.##.#.   ", "    ......    ",
    ];

    /// <summary>Draws the sign <paramref name="cell"/> times fourteen across.</summary>
    public static void Draw(GeometryBatch batch, BountyTier tier, Vector2 center, float cell, ColorRgba color)
    {
        ReadOnlySpan<string> rows = Rows(tier);
        BountyCellArt.Draw(batch, rows, center, cell, color, Mix(color, 255, 0.45f), Mix(color, 0, 0.42f));
    }

    private static string[] Rows(BountyTier tier) => tier switch
    {
        BountyTier.Wood => s_wood,
        BountyTier.Bronze => s_bronze,
        BountyTier.Iron => s_iron,
        BountyTier.Silver => s_silver,
        BountyTier.Gold => s_gold,
        BountyTier.Platinum => s_platinum,
        BountyTier.Mythril => s_mythril,
        BountyTier.Mythic or _ => s_mythic,
    };

    private static ColorRgba Mix(ColorRgba color, byte toward, float share) => new(
        (byte)(color.R + ((toward - color.R) * share)),
        (byte)(color.G + ((toward - color.G) * share)),
        (byte)(color.B + ((toward - color.B) * share)),
        color.A);
}
