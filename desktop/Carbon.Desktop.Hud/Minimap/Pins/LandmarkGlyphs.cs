// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Numerics;
using Carbon.Graphics.Batching.Common;
using Carbon.Graphics.Batching.Geometry;

namespace Carbon.Desktop.Hud.Minimap.Pins;

/// <summary>
/// The signs of places and of the airship, in square cells lit from the upper left. Each has a silhouette of its own, so
/// they are told apart without their colours. A cell is <see cref="WorldMapCell"/> pixels on the World Map and 1 on the minimap and the legend.
/// </summary>
internal static class LandmarkGlyphs
{
    /// <summary>The size of a cell of a sign on the World Map.</summary>
    public const float WorldMapCell = 2f;

    private static readonly ColorRgba s_temperateVillage = new(234, 179, 8, 255);
    private static readonly ColorRgba s_desertVillage = new(234, 128, 40, 255);
    private static readonly ColorRgba s_snowVillage = new(147, 197, 253, 255);
    private static readonly ColorRgba s_swampVillage = new(132, 204, 22, 255);

    // Two gabled houses, the nearer and taller one on the left.
    private static readonly string[] s_riverVillage =
    [
        "....@@..........",
        "...@+%@.........",
        "..@+%%=@........",
        ".@+%%%%=@..@@...",
        "@+%%%%%%=@@+%@..",
        "@@@@@@@@@@+%%=@.",
        ".@^^^^--@+%%%%=@",
        ".@^@@^--@@@@@@@@",
        ".@^@@^--@@^^--@.",
        ".@^@@^--@@^@--@.",
        ".@@@@@@@@@@@@@@.",
    ];

    // A dome between two flat roofs.
    private static readonly string[] s_desertHouses =
    [
        "......@@........",
        "....@@+%@@......",
        "...@++%%%=@.....",
        "...@+%%%%=@.....",
        "...@@@@@@@@@@@@@",
        "@@@@@^^^^-@+%%=@",
        "@+%=@^^^^-@@@@@@",
        "@@@@@^@@^-@^^^-@",
        ".@^-@^@@^-@^@^-@",
        ".@^-@^@@^-@^@^-@",
        ".@@@@@@@@@@@@@@@",
    ];

    // A log house under a steep roof of snow, with two cells of smoke over its chimney.
    private static readonly string[] s_snowHouse =
    [
        "...........++.",
        "......@@..@@@.",
        ".....@++@.@-@.",
        "....@++%%@@-@.",
        "...@++%%%%@@@.",
        "..@++%%%%%%@..",
        ".@++%%%%%%%%@.",
        "@@@@@@@@@@@@@@",
        ".@^^^^^^^^^^@.",
        ".@--^@@@^---@.",
        ".@^^^@@@^^^^@.",
        ".@@@@@@@@@@@@.",
    ];

    // A house on four posts.
    private static readonly string[] s_swampHouse =
    [
        ".......@@.......",
        ".....@@+%@@.....",
        "...@@++%%%=@@...",
        ".@@++%%%%%%%=@@.",
        "@@@@@@@@@@@@@@@@",
        "..@^^^^^^^^^-@..",
        "..@^^^@@@^^^-@..",
        "..@^^^@@@^^^-@..",
        ".@@@@@@@@@@@@@@.",
        ".@-@.@-@@-@.@-@.",
        ".@-@.@-@@-@.@-@.",
        ".@@@.@@@@@@.@@@.",
    ];

    // A small gate on a step.
    private static readonly string[] s_shrine =
    [
        "@@........@@",
        "@+@@@@@@@@=@",
        "@++++%%%%%=@",
        "@@@@@@@@@@@@",
        "..@+@..@=@..",
        ".@@+@@@@=@@.",
        ".@++%%%%%=@.",
        ".@@+@@@@=@@.",
        "..@+@..@=@..",
        "..@+@..@=@..",
        "@^^^^^^^^^-@",
        "@@@@@@@@@@@@",
    ];

    // A dark arch in rock, a lantern hung beside it.
    private static readonly string[] s_caveEntrance =
    [
        ".....@@@@.......",
        "...@@++%%@@.....",
        "..@++%%%%%%@....",
        ".@++%@@@@%%=@...",
        ".@+%@----@%=@@@.",
        "@++@------@=@.@.",
        "@+%@------@=@@@@",
        "@+%@------@=@^^@",
        "@+%@------@=@^^@",
        "@%%@------@==@@.",
        "@@@@@@@@@@@@@...",
    ];

    // The same arch with daylight in it and a ladder that stands out of its top.
    private static readonly string[] s_caveExit =
    [
        ".....@..@.....",
        "....@^@@^@....",
        "...@@^^^^@@...",
        "..@++^@@^%%@..",
        ".@++%@^^@%%=@.",
        ".@+%@-^^-@%=@.",
        "@++@-^--^-@=@.",
        "@+%@-^^^^-@=@.",
        "@+%@-^--^-@=@.",
        "@+%@-^^^^-@=@.",
        "@%%@-^--^-@==@",
        "@@@@@@@@@@@@@@",
    ];

    // A tall stone with a rune, on a step.
    private static readonly string[] s_waystone =
    [
        "....@@....",
        "...@++@...",
        "..@++%=@..",
        "..@+--%@..",
        "..@%--%@..",
        "..@%%--@..",
        "..@%--%@..",
        "..@%%%=@..",
        ".@@@@@@@@.",
        "@^^^^^^^^@",
        "@@@@@@@@@@",
    ];

    // A bed from its side: the head board, a pillow and a blanket.
    private static readonly string[] s_homeBed =
    [
        "@@...........",
        "@%@..........",
        "@%@..........",
        "@%@@@@@......",
        "@%@+++@@@@@@@",
        "@%@+++@^^^^^@",
        "@%@@@@@----^@",
        "@%%%%%%%%%%%@",
        "@@@@@@@@@@@@@",
        "@%@.......@%@",
        "@@@.......@@@",
    ];

    // Three gold crystals out of one rock.
    private static readonly string[] s_motherlode =
    [
        ".....@@.....",
        "....@++@....",
        ".@@.@+%@....",
        "@++@@+%@.@@.",
        "@+%@@%%@@++@",
        ".@%%@%=@@+%@",
        ".@%=@=%@%%=@",
        "@@@@@@@@@@@@",
        "@^^^^^^----@",
        ".@@@@@@@@@@.",
    ];

    // A war banner on its pole, torn at the fly: somebody holds the ground.
    private static readonly string[] s_outpostHeld =
    [
        "@@@.........",
        "@^@@@@@@@@@.",
        "@^@+++%%%%@.",
        "@^@+%@@%%@..",
        "@^@%%@@==@..",
        "@^@%====@...",
        "@^@@@@@@@@..",
        "@-@.........",
        "@-@.........",
        "@@@.........",
    ];

    // A fire on two crossed logs: a safe halt.
    private static readonly string[] s_outpostFreed =
    [
        ".....@......",
        "....@%@.....",
        "....@%%@.@..",
        "..@.@%+%@=@.",
        ".@=@%++%%=@.",
        ".@=%+++%%=@.",
        "..@=%++%=@..",
        ".@^^@@@@^^@.",
        ".@--^^^^--@.",
        "..@@@@@@@@..",
    ];

    // A tall house with a board hung out on its arm: an inn.
    private static readonly string[] s_inn =
    [
        "....@@........",
        "..@@+%@@......",
        "@@++%%%=@@....",
        "@@@@@@@@@@@@@@",
        ".@^^^^^-@..@..",
        ".@^^^^^-@@@@@@",
        ".@^@@^^-@@++%@",
        ".@^@@^^-@@%%=@",
        ".@^@@^^-@@@@@@",
        ".@@@@@@@@.....",
    ];

    // A banded tower whose lamp throws light both ways: a lighthouse.
    private static readonly string[] s_lighthouse =
    [
        "......@@......",
        "^.....==.....^",
        ".^^.@@@@@@.^^.",
        ".....@^^@.....",
        "....@@@@@@....",
        ".....@++@.....",
        ".....@==@.....",
        "....@++%%@....",
        "....@===%@....",
        "...@++++%%@...",
        "..@@@@@@@@@@..",
    ];

    // Three curls of steam over a pool in its stones.
    private static readonly string[] s_hotSpring =
    [
        "..@@..@@..@@..",
        "..@+..@+..@+..",
        "...@+..@+..@+.",
        "..@+..@+..@+..",
        ".@@@@@@@@@@@@.",
        "@%%^^^^^^^^%%@",
        "@%^^^^^^^^^^%@",
        "@==%%%%%%%%==@",
        ".@@@@@@@@@@@@.",
    ];

    // A hull heeled over in the water, its mast snapped: a wreck.
    private static readonly string[] s_shipwreck =
    [
        "..........@@..",
        ".....@@..@+@..",
        "....@++@@+@...",
        ".....@@++@....",
        "@@....@+@.....",
        "@+@@..@=@.....",
        "@++%@@@=@@@@@.",
        "@%%%%%%%%%%=@.",
        ".@=%%%%%%==@..",
        "^^@@=====@@^^.",
        "-^^^@@@@@^^^-^",
    ];

    // Columns standing and fallen under a broken gable, the water over their feet: a sunken temple.
    private static readonly string[] s_sunkenTemple =
    [
        "......@@......",
        "....@@++@.....",
        "..@@++%%@..@@.",
        "@@@@@@@@@@@@=@",
        ".@+=@.@+=@.@@.",
        ".@+=@.@+=@....",
        ".@+=@.@+=@.@@.",
        ".@+=@.@@@..@+@",
        "@@@@@@@@@@@@=@",
        "^^@^^^^^^^^@^^",
        "-^^^-^^^^-^^^-",
    ];

    // An envelope of three bands over its basket.
    private static readonly string[] s_balloon =
    [
        "...@@@@...",
        ".@@++%%@@.",
        "@++%%%%%=@",
        "@^^^^^^^-@",
        "@^^^^^^^-@",
        "@++%%%%%=@",
        ".@+%%%%=@.",
        "..@%%%=@..",
        "...@..@...",
        "..@@@@@@..",
        "..@----@..",
        "..@@@@@@..",
    ];

    /// <summary>Gets the colour of a waystone, as its light burns in the world.</summary>
    public static ColorRgba WaystoneColor { get; } = new(111, 200, 255, 255);

    /// <summary>Gets half the size of the waystone's sign drawn with cells of <paramref name="cell"/>.</summary>
    public static Vector2 WaystoneHalfSize(float cell) => Half(s_waystone, cell);

    /// <summary>Gets half the size of the home bed's sign drawn with cells of <paramref name="cell"/>.</summary>
    public static Vector2 HomeBedHalfSize(float cell) => Half(s_homeBed, cell);

    /// <summary>Gets the roof colour of a village of <paramref name="kind"/>.</summary>
    public static ColorRgba GetVillageColor(MapLandmarkKind kind) => kind switch
    {
        MapLandmarkKind.DesertVillage => s_desertVillage,
        MapLandmarkKind.SnowVillage => s_snowVillage,
        MapLandmarkKind.SwampVillage => s_swampVillage,
        MapLandmarkKind.None or MapLandmarkKind.RiverVillage or MapLandmarkKind.MountainShrine or MapLandmarkKind.CaveEntrance or
            MapLandmarkKind.CaveExit or MapLandmarkKind.Balloon or MapLandmarkKind.Motherlode or MapLandmarkKind.OutpostHeld or
            MapLandmarkKind.OutpostFreed or MapLandmarkKind.Inn or MapLandmarkKind.Lighthouse or MapLandmarkKind.HotSpring or
            MapLandmarkKind.Shipwreck or MapLandmarkKind.SunkenTemple or _ => s_temperateVillage,
    };

    /// <summary>Gets the cells of the sign of a place of <paramref name="kind"/>.</summary>
    public static ReadOnlySpan<string> Silhouette(MapLandmarkKind kind) => kind switch
    {
        MapLandmarkKind.DesertVillage => s_desertHouses,
        MapLandmarkKind.SnowVillage => s_snowHouse,
        MapLandmarkKind.SwampVillage => s_swampHouse,
        MapLandmarkKind.MountainShrine => s_shrine,
        MapLandmarkKind.CaveEntrance => s_caveEntrance,
        MapLandmarkKind.CaveExit => s_caveExit,
        MapLandmarkKind.Balloon => s_balloon,
        MapLandmarkKind.Motherlode => s_motherlode,
        MapLandmarkKind.OutpostHeld => s_outpostHeld,
        MapLandmarkKind.OutpostFreed => s_outpostFreed,
        MapLandmarkKind.Inn => s_inn,
        MapLandmarkKind.Lighthouse => s_lighthouse,
        MapLandmarkKind.HotSpring => s_hotSpring,
        MapLandmarkKind.Shipwreck => s_shipwreck,
        MapLandmarkKind.SunkenTemple => s_sunkenTemple,
        MapLandmarkKind.None or MapLandmarkKind.RiverVillage or _ => s_riverVillage,
    };

    /// <summary>Gets the cells of the airship's sign.</summary>
    public static ReadOnlySpan<string> AirshipSilhouette => s_balloon;

    /// <summary>Gets half the size of the sign of a place drawn with cells of <paramref name="cell"/>.</summary>
    public static Vector2 HalfSize(MapLandmarkKind kind, float cell) => Half(Silhouette(kind), cell);

    /// <summary>Gets half the size of the airship's sign drawn with cells of <paramref name="cell"/>.</summary>
    public static Vector2 AirshipHalfSize(float cell) => Half(s_balloon, cell);

    /// <summary>Draws the sign of a village: its houses, roofed in the colour of its land.</summary>
    public static void DrawVillage(GeometryBatch batch, Vector2 center, MapLandmarkKind kind, float cell)
    {
        ColorRgba roof = GetVillageColor(kind);
        if (kind == MapLandmarkKind.SnowVillage)
        {
            CellColors snow = new(new ColorRgba(255, 255, 255, 255), new ColorRgba(233, 241, 252, 255), roof, new ColorRgba(176, 128, 90, 255), new ColorRgba(124, 86, 62, 255));
            CellArt.Draw(batch, s_snowHouse, center, cell, in snow);
            return;
        }

        CellColors colors = new(MinimapPalette.Scale(roof, 1.22f), roof, MinimapPalette.Scale(roof, 0.72f), new ColorRgba(236, 224, 194, 255), new ColorRgba(168, 148, 118, 255));
        CellArt.Draw(batch, Silhouette(kind), center, cell, in colors);
    }

    /// <summary>Draws a Mountain Shrine: a small gate on a step.</summary>
    public static void DrawShrine(GeometryBatch batch, Vector2 center, float cell)
    {
        CellColors colors = new(new ColorRgba(174, 248, 232, 255), new ColorRgba(94, 234, 212, 255), new ColorRgba(45, 160, 148, 255), new ColorRgba(203, 213, 225, 255), new ColorRgba(120, 134, 154, 255));
        CellArt.Draw(batch, s_shrine, center, cell, in colors);
    }

    /// <summary>Draws a Cave Entrance: a dark arch in rock with a warm lantern.</summary>
    public static void DrawCaveEntrance(GeometryBatch batch, Vector2 center, float cell) =>
        DrawCave(batch, s_caveEntrance, center, cell, lit: new ColorRgba(251, 146, 60, 255), mouth: new ColorRgba(30, 26, 38, 255));

    /// <summary>Draws a Cave Exit: the same arch with daylight and a ladder.</summary>
    public static void DrawCaveExit(GeometryBatch batch, Vector2 center, float cell) =>
        DrawCave(batch, s_caveExit, center, cell, lit: new ColorRgba(146, 100, 58, 255), mouth: new ColorRgba(186, 230, 253, 255));

    /// <summary>Draws a waystone: a stone with a glowing rune.</summary>
    public static void DrawWaystone(GeometryBatch batch, Vector2 center, float cell)
    {
        CellColors colors = new(new ColorRgba(190, 232, 255, 255), WaystoneColor, new ColorRgba(58, 134, 190, 255), new ColorRgba(148, 163, 184, 255), new ColorRgba(245, 252, 255, 255));
        CellArt.Draw(batch, s_waystone, center, cell, in colors);
    }

    /// <summary>Draws the home bed: a pillow and a blanket on a wooden frame.</summary>
    public static void DrawHomeBed(GeometryBatch batch, Vector2 center, float cell)
    {
        CellColors colors = new(new ColorRgba(245, 240, 226, 255), new ColorRgba(156, 107, 56, 255), new ColorRgba(102, 64, 42, 255), new ColorRgba(214, 122, 62, 255), new ColorRgba(168, 90, 44, 255));
        CellArt.Draw(batch, s_homeBed, center, cell, in colors);
    }

    /// <summary>Draws a motherlode: gold crystals out of a rock.</summary>
    public static void DrawMotherlode(GeometryBatch batch, Vector2 center, float cell)
    {
        CellColors colors = new(new ColorRgba(255, 245, 190, 255), new ColorRgba(250, 204, 40, 255), new ColorRgba(190, 140, 24, 255), new ColorRgba(148, 163, 184, 255), new ColorRgba(100, 116, 139, 255));
        CellArt.Draw(batch, s_motherlode, center, cell, in colors);
    }

    /// <summary>Draws a held outpost: a red war banner.</summary>
    public static void DrawOutpostHeld(GeometryBatch batch, Vector2 center, float cell)
    {
        CellColors colors = new(new ColorRgba(255, 120, 110, 255), new ColorRgba(225, 45, 52, 255), new ColorRgba(150, 24, 36, 255), new ColorRgba(214, 178, 122, 255), new ColorRgba(140, 108, 72, 255));
        CellArt.Draw(batch, s_outpostHeld, center, cell, in colors);
    }

    /// <summary>Draws a freed outpost: its fire.</summary>
    public static void DrawOutpostFreed(GeometryBatch batch, Vector2 center, float cell)
    {
        CellColors colors = new(new ColorRgba(255, 236, 140, 255), new ColorRgba(251, 164, 40, 255), new ColorRgba(226, 92, 28, 255), new ColorRgba(166, 112, 66, 255), new ColorRgba(104, 68, 42, 255));
        CellArt.Draw(batch, s_outpostFreed, center, cell, in colors);
    }

    /// <summary>Draws a wayfarer inn: a house with its board hung out.</summary>
    public static void DrawInn(GeometryBatch batch, Vector2 center, float cell)
    {
        CellColors colors = new(new ColorRgba(226, 178, 255, 255), new ColorRgba(176, 112, 224, 255), new ColorRgba(120, 68, 166, 255), new ColorRgba(236, 224, 194, 255), new ColorRgba(168, 148, 118, 255));
        CellArt.Draw(batch, s_inn, center, cell, in colors);
    }

    /// <summary>Draws a lighthouse: a banded tower and its beam.</summary>
    public static void DrawLighthouse(GeometryBatch batch, Vector2 center, float cell)
    {
        CellColors colors = new(new ColorRgba(250, 246, 232, 255), new ColorRgba(188, 182, 176, 255), new ColorRgba(208, 74, 56, 255), new ColorRgba(255, 214, 92, 255), new ColorRgba(214, 160, 60, 255));
        CellArt.Draw(batch, s_lighthouse, center, cell, in colors);
    }

    /// <summary>Draws a hot spring: steam over a pool.</summary>
    public static void DrawHotSpring(GeometryBatch batch, Vector2 center, float cell)
    {
        CellColors colors = new(new ColorRgba(255, 232, 204, 255), new ColorRgba(84, 190, 196, 255), new ColorRgba(150, 222, 220, 255), new ColorRgba(150, 156, 170, 255), new ColorRgba(150, 156, 170, 255));
        CellArt.Draw(batch, s_hotSpring, center, cell, in colors);
    }

    /// <summary>Draws a wreck under the sea: a heeled hull and its snapped mast.</summary>
    public static void DrawShipwreck(GeometryBatch batch, Vector2 center, float cell)
    {
        CellColors colors = new(new ColorRgba(236, 204, 150, 255), new ColorRgba(172, 114, 66, 255), new ColorRgba(112, 72, 46, 255), new ColorRgba(96, 196, 226, 255), new ColorRgba(52, 130, 178, 255));
        CellArt.Draw(batch, s_shipwreck, center, cell, in colors);
    }

    /// <summary>Draws a sunken temple: columns under a broken gable.</summary>
    public static void DrawSunkenTemple(GeometryBatch batch, Vector2 center, float cell)
    {
        CellColors colors = new(new ColorRgba(214, 248, 232, 255), new ColorRgba(128, 196, 178, 255), new ColorRgba(78, 134, 130, 255), new ColorRgba(96, 196, 226, 255), new ColorRgba(52, 130, 178, 255));
        CellArt.Draw(batch, s_sunkenTemple, center, cell, in colors);
    }

    /// <summary>Draws the airship balloon.</summary>
    public static void DrawAirship(GeometryBatch batch, Vector2 center, float cell)
    {
        CellColors colors = new(new ColorRgba(255, 160, 130, 255), new ColorRgba(248, 113, 80, 255), new ColorRgba(190, 72, 52, 255), new ColorRgba(254, 232, 170, 255), new ColorRgba(160, 112, 70, 255));
        CellArt.Draw(batch, s_balloon, center, cell, in colors);
    }

    private static void DrawCave(GeometryBatch batch, ReadOnlySpan<string> shape, Vector2 center, float cell, ColorRgba lit, ColorRgba mouth)
    {
        CellColors colors = new(new ColorRgba(203, 213, 225, 255), new ColorRgba(148, 163, 184, 255), new ColorRgba(100, 116, 139, 255), lit, mouth);
        CellArt.Draw(batch, shape, center, cell, in colors);
    }

    private static Vector2 Half(ReadOnlySpan<string> shape, float cell) => new Vector2(shape[0].Length, shape.Length) * (cell * 0.5f);
}
