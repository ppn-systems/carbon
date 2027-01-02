// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;

namespace Carbon.Maps.Landmarks.Places;

/// <summary>
/// What the homes and the miners' camps of the underworld are built of (ADR-227 D12), three layouts each. Every one is
/// broken open on more than one side, so it can be walked into from wherever the way passes.
/// </summary>
internal static class RuinLayouts
{
    /// <summary>The floor laid level and bare round a layout, in tiles.</summary>
    public const int Yard = 2;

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
            "Wv..WuuuW",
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

    /// <summary>Gets the layout of a site of a kind.</summary>
    public static RuinLayout Of(PlaceKind kind, byte variant)
    {
        RuinLayout[] layouts = kind switch
        {
            PlaceKind.LeftHome => s_homes,
            PlaceKind.MinersCamp => s_camps,
            _ => throw new ArgumentOutOfRangeException(nameof(kind), kind, "Not a ruin."),
        };
        return layouts[variant % layouts.Length];
    }

    /// <summary>Gets how many layouts a kind of ruin has.</summary>
    public static int CountOf(PlaceKind kind) => kind switch
    {
        PlaceKind.LeftHome => s_homes.Length,
        PlaceKind.MinersCamp => s_camps.Length,
        _ => 0,
    };
}
