// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using Carbon.Maps.Landmarks.Places;

namespace Carbon.Maps.Underworld;

/// <summary>
/// What the ruins of the underworld are built of (ADR-227 D12), two or three layouts each. Every one is broken open on
/// more than one side, so it can be walked into from wherever the way passes. The great temple's middle is left empty for
/// the keeper, and what of it would stand on a way is not built, which is where its gates are.
/// </summary>
internal static class RuinLayouts
{
    /// <summary>The floor laid level and bare round a layout, in tiles.</summary>
    public const int Yard = 2;

    /// <summary>The level floor round a great temple, wide enough to walk from way to way outside its walls.</summary>
    public const int GreatYard = 4;

    private static readonly RuinLayout[] s_homes =
    [
        new(
            "WWWW.WWWW",
            "Ws.....sW",
            "W.th...uW",
            "..h.rr.uW",
            "W.....H..",
            "Wuu.....W",
            "WWW..RWWW"),
        new(
            "WWW.WWWWW",
            "WH..W..sW",
            "W...W.htW",
            "Wu......W",
            "....W....",
            "Wv.RWuuuW",
            "WW.WWW.WW"),
        new(
            ".WWWWW.",
            "Ws...sW",
            "W..r..W",
            "..th...",
            "W....uW",
            "WH..uuW",
            ".WW.WR."),
    ];

    private static readonly RuinLayout[] s_camps =
    [
        new(
            "C.....C",
            ".......",
            "..h....",
            "..hc..R",
            ".......",
            ".M.t...",
            "C......"),
        new(
            ".CC.p..",
            ".......",
            "R..c..M",
            "...h...",
            ".t....u",
            ".....uu",
            "p......"),
        new(
            "uu....p",
            ".M.....",
            "...h.C.",
            "..hc..C",
            ".......",
            ".R..t..",
            "p.....u"),
    ];

    private static readonly RuinLayout[] s_temples =
    [
        new(
            "WWW...WWW",
            "WT.....TW",
            "W.H.A.R.W",
            "...p.p...",
            ".........",
            "...p.p...",
            "W.......W",
            "WT.....TW",
            "WWu...uWW"),
        new(
            ".WWWWWWW.",
            "W..TAT..W",
            "W.......W",
            "Wp..R..pW",
            "W.......W",
            "up.....pu",
            "...H.....",
            "uu.....uu",
            "WW.....WW"),
        new(
            "p...u...p",
            ".WW.A.WW.",
            ".W.T.T.W.",
            "...R.....",
            "u.......u",
            ".....H...",
            ".W.....W.",
            ".WW...WW.",
            "p.......p"),
    ];

    private static readonly RuinLayout[] s_greatTemples =
    [
        new(
            "WWWWWWWWWWWWWWWWWWWWWWW",
            "W.......u.....u.......W",
            "W.H..R.....A.....R..H.W",
            "W..p...p...p...p...p..W",
            "W.....................W",
            "W....T.....T.....T....W",
            "W.....................W",
            "W..p...............p..W",
            "Wu...................uW",
            "W.u.................u.W",
            "W.....................W",
            "W..p.T...........T.p..W",
            "W.....................W",
            "W.u.................u.W",
            "Wu...................uW",
            "W..p...............p..W",
            "W.....................W",
            "W....T.....T.....T....W",
            "W.....................W",
            "W..p...p...p...p...p..W",
            "W.H..R...........R..H.W",
            "W.......u.....u.......W",
            "WWWWWWWWWWWWWWWWWWWWWWW"),
        new(
            "....WWWWWWWWWWWWWWW....",
            "....W....u...u....W....",
            "....WH...p...p...HW....",
            "...uW......T......Wu...",
            "WWWWW.p.........p.WWWWW",
            "W.R..T...........T..R.W",
            "W...p.............p...W",
            "W.....................W",
            "W.....................W",
            "Wup.................puW",
            "W.....................W",
            "W..T...............T..W",
            "W.....................W",
            "Wup.................puW",
            "W.....................W",
            "W.....................W",
            "W...p.............p...W",
            "W.R..T...........T..R.W",
            "WWWWW.p.........p.WWWWW",
            "...uW......T......Wu...",
            "....WH...p...p...HW....",
            "....W....u...u....W....",
            "....WWWWWWWWWWWWWWW...."),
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
