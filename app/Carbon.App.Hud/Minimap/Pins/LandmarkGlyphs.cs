// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Numerics;
using Carbon.App.Hud.Minimap.Markers;
using Carbon.Graphics.Batching.Common;
using Carbon.Graphics.Batching.Geometry;

namespace Carbon.App.Hud.Minimap.Pins;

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

    // A round well of stone seen from above, dark to its bottom.
    private static readonly string[] s_deepShaft =
    [
        "....@@@@@@....",
        "..@@++++++@@..",
        ".@++@@@@@@%%@.",
        "@++@------@%=@",
        "@+@--------@=@",
        "@+@--------@=@",
        "@%@--------@=@",
        "@%%@------@==@",
        ".@%%@@@@@@==@.",
        "..@@%%%===@@..",
        "....@@@@@@....",
    ];

    // A ladder with an arrow over it: the way up.
    private static readonly string[] s_deepAscent =
    [
        "......@@......",
        ".....@^^@.....",
        "....@^^^^@....",
        "...@^^^^^^@...",
        "..@@@@^^@@@@..",
        ".....@^^@.....",
        "...@+@@@@=@...",
        "...@+@..@=@...",
        "...@+@@@@=@...",
        "...@+@..@=@...",
        "...@+@@@@=@...",
        "...@@@..@@@...",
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

    // The Root Fire in its stone bowl.
    private static readonly string[] s_keeperLair =
    [
        ".....@@.....",
        "....@+@.....",
        "....@++@@...",
        "...@%++%@...",
        "..@%+++%%@..",
        "..@%=++=%@..",
        ".@@@@@@@@@@.",
        ".@^^^^^^--@.",
        "..@@^^--@@..",
        "....@@@@....",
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

    // A low, wide house whose gable is broken open on one side, with a dark doorway: a home left behind.
    private static readonly string[] s_leftHome =
    [
        ".....@@.........",
        "...@@++@........",
        ".@@++%%@......@.",
        "@++%%%%%@...@@=@",
        "@@@@@@@@@@@@@@@@",
        ".@^^^^^^^^^^^^@.",
        ".@^^@@@@^^^^^^@.",
        ".@^^@--@^^^^^^@.",
        ".@@@@--@@@@@@@@.",
    ];

    // A pick over a small fire: a camp of miners.
    private static readonly string[] s_minersCamp =
    [
        "..@@@@@@@@....",
        ".@+++%%==@....",
        "@+@@@^^@@=@...",
        "@@...^^...@@..",
        ".....^^.......",
        ".....^^...@...",
        ".....^^..@+@..",
        ".....^^.@++%@.",
        ".....^^.@%%=@.",
        ".....@@..@@@..",
    ];

    // A flame over an altar: a temple of the Root Fire.
    private static readonly string[] s_rootTemple =
    [
        "......@@......",
        ".....@^^@.....",
        "....@^--^@....",
        "....@^--^@....",
        ".....@^^@.....",
        "..@@@@@@@@@@..",
        "..@+++%%%==@..",
        "...@+%%%%=@...",
        "...@+%%%%=@...",
        "..@@@@@@@@@@..",
    ];

    // The flame between two pillars under a lintel: a great temple.
    private static readonly string[] s_greatTemple =
    [
        "@@@@@@@@@@@@@@",
        "@++++%%%%====@",
        "@@@@@@@@@@@@@@",
        ".@+@..@@..@=@.",
        ".@+@.@^^@.@=@.",
        ".@+@@^--^@@=@.",
        ".@+@@^--^@@=@.",
        ".@+@.@^^@.@=@.",
        "@@@@@@@@@@@@@@",
        "@%%%%%%%%%%%%@",
        "@@@@@@@@@@@@@@",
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
    public static ColorRgba GetVillageColor(MapLandmarkKind kind) =>
        kind == MapLandmarkKind.DesertVillage ? s_desertVillage
        : kind == MapLandmarkKind.SnowVillage ? s_snowVillage
        : kind == MapLandmarkKind.SwampVillage ? s_swampVillage
        : s_temperateVillage;

    /// <summary>Gets the cells of the sign of a place of <paramref name="kind"/>.</summary>
    public static ReadOnlySpan<string> Silhouette(MapLandmarkKind kind) => Art(kind).Cells;

    /// <summary>Gets the cells of the airship's sign.</summary>
    public static ReadOnlySpan<string> AirshipSilhouette => s_balloon;

    /// <summary>Gets half the size of the sign of a place drawn with cells of <paramref name="cell"/>.</summary>
    public static Vector2 HalfSize(MapLandmarkKind kind, float cell) => Half(Silhouette(kind), cell);

    /// <summary>Gets half the size of the airship's sign drawn with cells of <paramref name="cell"/>.</summary>
    public static Vector2 AirshipHalfSize(float cell) => Half(s_balloon, cell);

    /// <summary>Draws the sign of a place of <paramref name="kind"/>; a village is roofed in the colour of its land.</summary>
    public static void Draw(GeometryBatch batch, Vector2 center, MapLandmarkKind kind, float cell)
    {
        SignArt art = Art(kind);
        CellColors colors = art.Colors;
        CellArt.Draw(batch, art.Cells, center, cell, in colors);
    }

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

    // The cells of a place's sign and their colours.
    private static SignArt Art(MapLandmarkKind kind) => kind switch
    {
        MapLandmarkKind.RiverVillage => new(s_riverVillage, VillageColors(kind)),
        MapLandmarkKind.DesertVillage => new(s_desertHouses, VillageColors(kind)),
        MapLandmarkKind.SnowVillage => new(s_snowHouse, new(new ColorRgba(255, 255, 255, 255), new ColorRgba(233, 241, 252, 255), s_snowVillage, new ColorRgba(176, 128, 90, 255), new ColorRgba(124, 86, 62, 255))),
        MapLandmarkKind.SwampVillage => new(s_swampHouse, VillageColors(kind)),
        MapLandmarkKind.MountainShrine => new(s_shrine, new(new ColorRgba(174, 248, 232, 255), new ColorRgba(94, 234, 212, 255), new ColorRgba(45, 160, 148, 255), new ColorRgba(203, 213, 225, 255), new ColorRgba(120, 134, 154, 255))),
        MapLandmarkKind.CaveEntrance => new(s_caveEntrance, CaveColors(lit: new ColorRgba(251, 146, 60, 255), mouth: new ColorRgba(30, 26, 38, 255))),
        MapLandmarkKind.CaveExit => new(s_caveExit, CaveColors(lit: new ColorRgba(146, 100, 58, 255), mouth: new ColorRgba(186, 230, 253, 255))),
        MapLandmarkKind.DeepShaft => new(s_deepShaft, CaveColors(lit: new ColorRgba(94, 234, 212, 255), mouth: new ColorRgba(8, 34, 44, 255))),
        MapLandmarkKind.DeepAscent => new(s_deepAscent, CaveColors(lit: new ColorRgba(94, 180, 170, 255), mouth: new ColorRgba(255, 222, 150, 255))),
        MapLandmarkKind.Balloon => new(s_balloon, new(new ColorRgba(255, 160, 130, 255), new ColorRgba(248, 113, 80, 255), new ColorRgba(190, 72, 52, 255), new ColorRgba(254, 232, 170, 255), new ColorRgba(160, 112, 70, 255))),
        MapLandmarkKind.Motherlode => new(s_motherlode, new(new ColorRgba(255, 245, 190, 255), new ColorRgba(250, 204, 40, 255), new ColorRgba(190, 140, 24, 255), new ColorRgba(148, 163, 184, 255), new ColorRgba(100, 116, 139, 255))),
        MapLandmarkKind.OutpostHeld => new(s_outpostHeld, new(new ColorRgba(255, 120, 110, 255), new ColorRgba(225, 45, 52, 255), new ColorRgba(150, 24, 36, 255), new ColorRgba(214, 178, 122, 255), new ColorRgba(140, 108, 72, 255))),
        MapLandmarkKind.OutpostFreed => new(s_outpostFreed, new(new ColorRgba(255, 236, 140, 255), new ColorRgba(251, 164, 40, 255), new ColorRgba(226, 92, 28, 255), new ColorRgba(166, 112, 66, 255), new ColorRgba(104, 68, 42, 255))),
        MapLandmarkKind.Inn => new(s_inn, new(new ColorRgba(226, 178, 255, 255), new ColorRgba(176, 112, 224, 255), new ColorRgba(120, 68, 166, 255), new ColorRgba(236, 224, 194, 255), new ColorRgba(168, 148, 118, 255))),
        MapLandmarkKind.Lighthouse => new(s_lighthouse, new(new ColorRgba(250, 246, 232, 255), new ColorRgba(188, 182, 176, 255), new ColorRgba(208, 74, 56, 255), new ColorRgba(255, 214, 92, 255), new ColorRgba(214, 160, 60, 255))),
        MapLandmarkKind.HotSpring => new(s_hotSpring, new(new ColorRgba(255, 232, 204, 255), new ColorRgba(84, 190, 196, 255), new ColorRgba(150, 222, 220, 255), new ColorRgba(150, 156, 170, 255), new ColorRgba(150, 156, 170, 255))),
        MapLandmarkKind.Shipwreck => new(s_shipwreck, new(new ColorRgba(236, 204, 150, 255), new ColorRgba(172, 114, 66, 255), new ColorRgba(112, 72, 46, 255), new ColorRgba(96, 196, 226, 255), new ColorRgba(52, 130, 178, 255))),
        MapLandmarkKind.SunkenTemple => new(s_sunkenTemple, new(new ColorRgba(214, 248, 232, 255), new ColorRgba(128, 196, 178, 255), new ColorRgba(78, 134, 130, 255), new ColorRgba(96, 196, 226, 255), new ColorRgba(52, 130, 178, 255))),
        MapLandmarkKind.LeftHome => new(s_leftHome, new(new ColorRgba(214, 196, 178, 255), new ColorRgba(166, 146, 132, 255), new ColorRgba(112, 98, 92, 255), new ColorRgba(150, 120, 96, 255), new ColorRgba(70, 58, 52, 255))),
        MapLandmarkKind.MinersCamp => new(s_minersCamp, new(new ColorRgba(214, 222, 232, 255), new ColorRgba(148, 163, 184, 255), new ColorRgba(100, 116, 139, 255), new ColorRgba(166, 112, 66, 255), new ColorRgba(255, 214, 92, 255))),
        MapLandmarkKind.RootTemple => new(s_rootTemple, new(new ColorRgba(255, 214, 200, 255), new ColorRgba(206, 138, 120, 255), new ColorRgba(138, 86, 78, 255), new ColorRgba(255, 146, 52, 255), new ColorRgba(255, 230, 140, 255))),
        MapLandmarkKind.GreatTemple => new(s_greatTemple, new(new ColorRgba(255, 232, 160, 255), new ColorRgba(226, 180, 74, 255), new ColorRgba(164, 116, 40, 255), new ColorRgba(255, 110, 52, 255), new ColorRgba(255, 236, 150, 255))),
        MapLandmarkKind.KeeperLair => new(s_keeperLair, new(new ColorRgba(255, 244, 180, 255), new ColorRgba(255, 140, 40, 255), new ColorRgba(200, 50, 30, 255), new ColorRgba(150, 130, 140, 255), new ColorRgba(90, 76, 90, 255))),
        MapLandmarkKind.None or _ => throw new ArgumentOutOfRangeException(nameof(kind), kind, "No sign is drawn for this place."),
    };

    private static CellColors VillageColors(MapLandmarkKind kind)
    {
        ColorRgba roof = GetVillageColor(kind);
        return new(MinimapPalette.Scale(roof, 1.22f), roof, MinimapPalette.Scale(roof, 0.72f), new ColorRgba(236, 224, 194, 255), new ColorRgba(168, 148, 118, 255));
    }

    private static CellColors CaveColors(ColorRgba lit, ColorRgba mouth) =>
        new(new ColorRgba(203, 213, 225, 255), new ColorRgba(148, 163, 184, 255), new ColorRgba(100, 116, 139, 255), lit, mouth);

    private static Vector2 Half(ReadOnlySpan<string> shape, float cell) => new Vector2(shape[0].Length, shape.Length) * (cell * 0.5f);

    private readonly record struct SignArt(string[] Cells, CellColors Colors);
}
