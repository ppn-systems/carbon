// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Numerics;
using Carbon.Graphics.Batching.Common;
using Carbon.Graphics.Batching.Geometry;

namespace Carbon.Desktop.Hud.Minimap.Pins;

/// <summary>The marks of places: villages, shrines, caves and the airship.</summary>
internal static class LandmarkGlyphs
{
    private static readonly ColorRgba s_outline = new(12, 16, 24, 248);
    private static readonly ColorRgba s_shrine = new(94, 234, 212, 255);
    private static readonly ColorRgba s_gold = new(250, 204, 21, 255);
    private static readonly ColorRgba s_airship = new(248, 113, 80, 255);
    private static readonly ColorRgba s_airshipBand = new(254, 232, 170, 255);
    private static readonly ColorRgba s_caveStone = new(148, 163, 184, 255);
    private static readonly ColorRgba s_caveVoid = new(15, 23, 42, 255);
    private static readonly ColorRgba s_caveLantern = new(251, 146, 60, 255);
    private static readonly ColorRgba s_caveExit = new(56, 189, 248, 255);
    private static readonly ColorRgba s_caveExitCore = new(224, 242, 254, 255);
    private static readonly ColorRgba s_temperateVillage = new(234, 179, 8, 255);
    private static readonly ColorRgba s_desertVillage = new(234, 128, 40, 255);
    private static readonly ColorRgba s_snowVillage = new(147, 197, 253, 255);
    private static readonly ColorRgba s_swampVillage = new(132, 204, 22, 255);
    private static readonly ColorRgba s_wall = new(236, 224, 194, 255);
    private static readonly ColorRgba s_wallShade = new(168, 148, 118, 255);

    // Two houses, the nearer and taller one on the left; R and r are roof light and shade, L and S the walls.
    private static readonly string[] s_village =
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

    /// <summary>Gets the roof colour of a village of <paramref name="kind"/>.</summary>
    public static ColorRgba GetVillageColor(MapLandmarkKind kind) => kind switch
    {
        MapLandmarkKind.DesertVillage => s_desertVillage,
        MapLandmarkKind.SnowVillage => s_snowVillage,
        MapLandmarkKind.SwampVillage => s_swampVillage,
        MapLandmarkKind.None or MapLandmarkKind.RiverVillage or MapLandmarkKind.MountainShrine or MapLandmarkKind.CaveEntrance or
            MapLandmarkKind.CaveExit or _ => s_temperateVillage,
    };

    /// <summary>Draws the village sign: two roofed houses, the roofs in the village's colour.</summary>
    public static void DrawVillage(GeometryBatch batch, Vector2 center, MapLandmarkKind kind, float cell = 2f)
    {
        ColorRgba roof = GetVillageColor(kind);
        CellColors colors = new(MinimapPalette.Scale(roof, 1.22f), roof, MinimapPalette.Scale(roof, 0.72f), s_wall, s_wallShade);
        CellArt.Draw(batch, s_village, center, cell, in colors);
    }

    /// <summary>Draws a Mountain Shrine diamond landmark.</summary>
    public static void DrawShrine(GeometryBatch batch, Vector2 center, float radius)
    {
        GlyphShapes.Diamond(batch, center, radius, radius * 1.15f, s_shrine, s_outline);
        batch.FillCircle(center, MathF.Max(1.3f, radius * 0.30f), s_gold, 8);
    }

    /// <summary>Draws a Cave Entrance arch landmark with a warm lantern glow inside the dark portal.</summary>
    public static void DrawCaveEntrance(GeometryBatch batch, Vector2 center, float radius)
    {
        float r = radius;
        RectangleF baseOut = new(center.X - r - 1.2f, center.Y - (r * 0.1f), (r * 2f) + 2.4f, (r * 0.9f) + 1.3f);
        batch.FillCircle(new Vector2(center.X, center.Y - (r * 0.1f)), r + 1.2f, s_outline, 12);
        batch.FillRectangle(in baseOut, s_outline);

        RectangleF stoneBase = new(center.X - r, center.Y - (r * 0.1f), r * 2f, r * 0.85f);
        batch.FillCircle(new Vector2(center.X, center.Y - (r * 0.1f)), r, s_caveStone, 12);
        batch.FillRectangle(in stoneBase, s_caveStone);

        float innerR = r * 0.62f;
        RectangleF mouth = new(center.X - innerR, center.Y + (r * 0.05f), innerR * 2f, r * 0.7f);
        batch.FillCircle(new Vector2(center.X, center.Y + (r * 0.05f)), innerR, s_caveVoid, 10);
        batch.FillRectangle(in mouth, s_caveVoid);

        batch.FillCircle(new Vector2(center.X, center.Y + (r * 0.25f)), MathF.Max(1.2f, r * 0.26f), s_caveLantern, 8);
    }

    /// <summary>Draws a Cave Exit daylight beacon landmark with an upward ascent chevron.</summary>
    public static void DrawCaveExit(GeometryBatch batch, Vector2 center, float radius)
    {
        batch.DrawCircle(center, radius + 1.8f, s_caveExit with { A = 190 }, 12, 1.2f);
        GlyphShapes.Diamond(batch, center, radius, radius * 1.05f, s_caveExit, s_outline);
        Vector2 top = new(center.X, center.Y - (radius * 0.56f));
        Vector2 left = new(center.X - (radius * 0.45f), center.Y + (radius * 0.25f));
        Vector2 right = new(center.X + (radius * 0.45f), center.Y + (radius * 0.25f));
        batch.FillTriangle(top, left, right, s_caveExitCore);
    }

    /// <summary>Draws the airship balloon: a round envelope over its basket.</summary>
    public static void DrawAirship(GeometryBatch batch, Vector2 center, float radius)
    {
        Vector2 envelope = new(center.X, center.Y - (radius * 0.3f));
        float basket = radius * 0.7f;
        RectangleF outline = new(center.X - (basket * 0.5f) - 1f, center.Y + (radius * 0.6f) - 1f, basket + 2f, (basket * 0.7f) + 2f);
        RectangleF fill = new(center.X - (basket * 0.5f), center.Y + (radius * 0.6f), basket, basket * 0.7f);
        batch.FillCircle(envelope, radius + 1.3f, s_outline, 14);
        batch.FillRectangle(in outline, s_outline);
        batch.FillCircle(envelope, radius, s_airship, 14);
        batch.FillCircle(envelope, radius * 0.4f, s_airshipBand, 10);
        batch.FillRectangle(in fill, s_airshipBand);
    }
}
