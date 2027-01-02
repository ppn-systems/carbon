// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using Carbon.Maps.Landmarks.Places;

namespace Carbon.Maps.Underworld;

/// <summary>
/// What the ruins of the underworld are built of (ADR-227 D12), two or three layouts each, drawn in the signs
/// <see cref="RuinLayout"/> reads. Nothing tall has a wall directly south of it, and no chest, stone, cache or fire stands
/// in the two tiles north of it, where it would be hidden. The great temple's middle is left empty for the keeper, and its
/// walls are one ring: what of it a way crosses is not built, which is where its gates are.
/// </summary>
internal static class RuinLayouts
{
    /// <summary>The floor laid level and bare round a layout, in tiles.</summary>
    public const int Yard = 2;

    /// <summary>The level floor round a great temple, wide enough to walk from way to way outside its walls.</summary>
    public const int GreatYard = 4;

    private static readonly RuinLayout[] s_homes =
    [
        // The long room, its east end fallen in.
        new(
            "WWGggWWu...",
            "W......u...",
            "W.x.....u..",
            "W.........W",
            "..........W",
            "W..H...x.RW",
            "WW..WWWWWWW")
        { Focus = (-2, -3), Opening = (-5, 1) },
        // The round house, fallen to the south-west.
        new(
            ".WWGggWW.",
            "WW.....WW",
            "W.......W",
            "W..x....W",
            "........W",
            "u......x.",
            "uu..H..R.",
            ".u.....WW",
            "..WW.WWW.")
        { Focus = (0, -4), Opening = (-4, 0), Fallen = RuinSide.West },
        // Two wings, a tower in one and the hearth in the other.
        new(
            "WWWW.......",
            "W..W.......",
            "W..WWWGggWW",
            "W.x.......W",
            "W.........W",
            "...H......u",
            "W......x.uu",
            "WR....uu..u",
            "WWWW.uu....")
        { Focus = (2, -2), Opening = (-5, 1) },
    ];

    private static readonly RuinLayout[] s_camps =
    [
        // A shelter, a fire and what was carried down.
        new(
            "...Lll...",
            ".........",
            ".C..c..M.",
            "C......R.",
            ".........")
        { Focus = (0, 0), Opening = (0, 2) },
        // Pitched against the corner of a broken wall.
        new(
            "WWW......",
            "W..Lll...",
            "W........",
            ".....c.C.",
            ".x.....CM",
            "..R......",
            "..u......")
        { Focus = (1, 0), Opening = (0, 3) },
        // Strung out along a way.
        new(
            "..Lll....",
            ".......C.",
            ".........",
            "M...c....",
            ".........",
            ".....x.R.",
            ".CC......")
        { Focus = (0, 0), Opening = (4, 0) },
    ];

    private static readonly RuinLayout[] s_temples =
    [
        // A nave with columns down both sides.
        new(
            "WWWWWWWWW",
            "W.......W",
            "W..Bbb..W",
            "W.......W",
            "WS.....Su",
            "...H....u",
            "WS.....uu",
            "W......uu",
            "WS....RSW",
            ".........",
            "..u...u..")
        { Focus = (0, -3), Opening = (-4, 0) },
        // A round apse before an open court.
        new(
            "...WWWWW...",
            ".WWW...WWW.",
            ".W.......W.",
            "WW..Bbb..WW",
            "W.........W",
            "S.........S",
            "...........",
            "S....H.....",
            "..........u",
            "..S...R.Suu",
            ".....uu.u..")
        { Focus = (0, -2), Opening = (0, 5) },
        // A cell for the bowl before rows of columns.
        new(
            "WWWWWWWWWWW",
            "W.........W",
            "W.Bbb...H.W",
            "W.........W",
            "WW.......uu",
            ".........uu",
            ".S..S..S.u.",
            "...........",
            ".S..S..uu..",
            ".........R.",
            "...........")
        { Focus = (-2, -3), Opening = (0, 5) },
    ];

    private static readonly RuinLayout[] s_greatTemples =
    [
        // A square with a colonnade.
        new(
            "WWWWWWWWWWWWWWWWWWWWWWW",
            "W....u........H.....u.W",
            "W.....................W",
            "W..K..S..S...S..S..K..W",
            "W......H..............W",
            "W....................HW",
            "W..S...............S..W",
            "W.....................W",
            "WH....................W",
            "W..S...............S..W",
            "W.....................W",
            "W.....................W",
            "W.....................W",
            "W..S...............S..W",
            "W....................RW",
            "WR....................W",
            "W..S...............S..W",
            "W.....................W",
            "W.......R......R......W",
            "W..K..S..S...S..S..K..W",
            "Wu.....u..............W",
            "W.................u...W",
            "WWWWWWWWWWWWWWWWWWWWWWW"),
        // An octagon.
        new(
            ".....WWWWWWWWWWWWW.....",
            "....WW..R.......RWW....",
            "...WW.............WW...",
            "..WW.....S...S.....WW..",
            ".WW..............u..WW.",
            "WW..K.............K..WW",
            "W..SR..............S..W",
            "W...................u.W",
            "W....................RW",
            "W..S...............S..W",
            "W.....................W",
            "W.....................W",
            "W.u...................W",
            "W..S...............S..W",
            "WH................H...W",
            "W.....................W",
            "W..S...............S..W",
            "WW..K.............K..WW",
            ".WW.................WW.",
            "..WW....HS...SH....WW..",
            "...WW.........u...WW...",
            "....WW.u.........WW....",
            ".....WWWWWWWWWWWWW....."),
    ];

    /// <summary>Gets the layout of a site of a kind.</summary>
    public static RuinLayout Of(PlaceKind kind, byte variant)
    {
        RuinLayout[] layouts = LayoutsOf(kind);
        return layouts.Length > 0
            ? layouts[variant % layouts.Length]
            : throw new ArgumentOutOfRangeException(nameof(kind), kind, "Not a ruin.");
    }

    /// <summary>Gets how many layouts a kind of ruin has, none for another place.</summary>
    public static int CountOf(PlaceKind kind) => LayoutsOf(kind).Length;

    private static RuinLayout[] LayoutsOf(PlaceKind kind)
    {
        if (kind == PlaceKind.LeftHome)
        {
            return s_homes;
        }

        if (kind == PlaceKind.MinersCamp)
        {
            return s_camps;
        }

        return kind == PlaceKind.RootTemple ? s_temples : kind == PlaceKind.GreatTemple ? s_greatTemples : [];
    }
}
