// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;

namespace Carbon.Maps.Landmarks.Outposts;

/// <summary>The drawn layouts of each kind (ADR-205 D1), 11 to 17 tiles across.</summary>
public static class OutpostLayouts
{
    /// <summary>The farthest a layout reaches from its banner.</summary>
    public const int MaxReach = 8;

    private static readonly OutpostLayout[] s_camp =
    [
        new(
            "ffffff.ffffff",
            "f...g.......f",
            "f.ss.....c..f",
            "f.s.........f",
            "f...g...g...f",
            "f.....L.....f",
            "......X.....g",
            "f...........f",
            "f..b.....b..f",
            "f.g.......g.f",
            "f.....c..ss.f",
            "f...........f",
            "fffff...fffff"),
        new(
            "..ffffffff...",
            ".f........f..",
            "f..ss.g....f.",
            "f..........f.",
            "f..........f.",
            "f.g...L...g.f",
            "b.....X.....b",
            "b.....c.....b",
            "f.g.......g.f",
            "f..........f.",
            ".f.......ss..",
            "..f...g...f..",
            "...ff...ff..."),
        new(
            "fff..fff..fff",
            "f...........f",
            "f.s..g.g..s.f",
            "....bb.bb....",
            "....b...b....",
            "f.g...L...g.f",
            "f.....X.....f",
            "f.c.......c.f",
            "....b...b....",
            "....bb.bb....",
            "f.s...g...s.f",
            "f...........f",
            "fff..fff..fff"),
    ];

    private static readonly OutpostLayout[] s_tower =
    [
        new(
            "..www.www..",
            ".w.......w.",
            "w..g...g..w",
            "w...p.p...w",
            "w..p.L.p..w",
            ".....X.....",
            "w..p...p..g",
            "w.g.p.p...w",
            "w.........w",
            ".w..t.t..w.",
            "..ww...ww.."),
        new(
            "wwww...wwww",
            "w.g.......w",
            "w..t...t..w",
            "w...www...w",
            "....w.w....",
            "..g..X..g..",
            ".....L.....",
            "w..p...p..w",
            "w.........w",
            "w..g...g..w",
            "www.....www"),
        new(
            "...wwwww...",
            "..w.g.g.w..",
            ".w..t.t..w.",
            "w..p...p..w",
            "w.g..L..g.w",
            "w....X....w",
            "w.........w",
            ".w.p...p.w.",
            "..w..g..w..",
            "...w...w...",
            "...p...p..."),
    ];

    private static readonly OutpostLayout[] s_altar =
    [
        new(
            "......p......",
            "...p.....p...",
            "..t...g...t..",
            "..g.......g..",
            ".....nnn.....",
            ".....nLn.....",
            "p...gnXng...p",
            ".....nnn.....",
            "..g.......g..",
            "..t.......t..",
            "...p.....p...",
            "......p......",
            "............."),
        new(
            "p...p...p...p",
            "..g.......g..",
            "....t...t....",
            ".....g.g.....",
            "p...nnnnn...p",
            "....n.L.n....",
            "..t.n.X.n.t..",
            "....n...n....",
            "p...nn.nn...p",
            ".....g.g.....",
            "....t...t....",
            "..g.......g..",
            "p...p...p...p"),
        new(
            "....p.p.p....",
            "..p.......p..",
            ".p..t...t..p.",
            ".....ggg.....",
            "p...........p",
            ".g...nLn...g.",
            "p.t..nXn..t.p",
            ".g...nnn...g.",
            "p...........p",
            ".....g.g.....",
            ".p..t...t..p.",
            "..p.......p..",
            "....p...p...."),
    ];

    /// <summary>Gets the layouts of a kind.</summary>
    public static ReadOnlySpan<OutpostLayout> Of(OutpostKind kind) => kind switch
    {
        OutpostKind.BrokenWatchtower => s_tower,
        OutpostKind.AshenAltar => s_altar,
        OutpostKind.GnollCamp or _ => s_camp,
    };

    /// <summary>Gets the layout of a site.</summary>
    public static OutpostLayout Of(in OutpostSite site)
    {
        ReadOnlySpan<OutpostLayout> layouts = Of(site.Kind);
        return layouts[site.Variant % layouts.Length];
    }
}
