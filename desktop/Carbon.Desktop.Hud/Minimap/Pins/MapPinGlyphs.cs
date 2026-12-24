// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Numerics;
using Carbon.Graphics.Batching.Common;
using Carbon.Maps.Landmarks;
using Carbon.Graphics.Batching.Geometry;

namespace Carbon.Desktop.Hud.Minimap.Pins;

/// <summary>
/// Crisp vector-geometry glyph drawing for World Map / Minimap waypoints, navigation arrows, shrines, bosses,
/// and last-death markers (zero-allocation, no extra bitmap assets needed).
/// </summary>
internal static class MapPinGlyphs
{
    private static readonly ColorRgba s_outline = new(12, 16, 24, 248);
    private static readonly ColorRgba s_targetColor = new(245, 196, 66, 255);
    private static readonly ColorRgba s_homeColor = new(74, 222, 128, 255);
    private static readonly ColorRgba s_dangerColor = new(248, 82, 82, 255);
    private static readonly ColorRgba s_treasureColor = new(56, 214, 244, 255);
    private static readonly ColorRgba s_starColor = new(196, 148, 255, 255);
    private static readonly ColorRgba s_shrineColor = new(94, 234, 212, 255);
    private static readonly ColorRgba s_bossColor = new(244, 63, 94, 255);
    private static readonly ColorRgba s_airshipColor = new(248, 113, 80, 255);
    private static readonly ColorRgba s_airshipBand = new(254, 232, 170, 255);
    private static readonly ColorRgba s_bossRim = new(250, 204, 21, 255);
    private static readonly ColorRgba s_eliteColor = new(249, 115, 22, 255);
    private static readonly ColorRgba s_otherPlayerColor = new(56, 189, 248, 255);
    private static readonly ColorRgba s_monsterColor = new(239, 68, 68, 255);
    private static readonly ColorRgba s_npcColor = new(250, 204, 21, 255);
    private static readonly ColorRgba s_wandererColor = new(232, 121, 249, 255);
    private static readonly ColorRgba s_traderColor = new(252, 211, 77, 255);
    private static readonly ColorRgba s_smithColor = new(148, 163, 184, 255);
    private static readonly ColorRgba s_temperateVillage = new(234, 179, 8, 255);
    private static readonly ColorRgba s_desertVillage = new(234, 128, 40, 255);
    private static readonly ColorRgba s_snowVillage = new(147, 197, 253, 255);
    private static readonly ColorRgba s_swampVillage = new(132, 204, 22, 255);
    private static readonly ColorRgba s_caveStoneColor = new(148, 163, 184, 255);
    private static readonly ColorRgba s_caveVoidColor = new(15, 23, 42, 255);
    private static readonly ColorRgba s_caveLanternColor = new(251, 146, 60, 255);
    private static readonly ColorRgba s_caveExitColor = new(56, 189, 248, 255);
    private static readonly ColorRgba s_caveExitCore = new(224, 242, 254, 255);

    /// <summary>Gets the primary accent color for <paramref name="icon"/>.</summary>
    public static ColorRgba GetPinColor(MapPinIconKind icon) => icon switch
    {
        MapPinIconKind.Home => s_homeColor,
        MapPinIconKind.Danger => s_dangerColor,
        MapPinIconKind.Treasure => s_treasureColor,
        MapPinIconKind.Star => s_starColor,
        MapPinIconKind.Target or _ => s_targetColor,
    };

    /// <summary>Draws a custom waypoint pin glyph centered at <paramref name="center"/>.</summary>
    public static void DrawPin(GeometryBatch batch, Vector2 center, MapPinIconKind icon, float radius, bool isActiveRoute = false, bool isSelected = false)
    {
        ColorRgba fill = GetPinColor(icon);
        if (isActiveRoute)
        {
            batch.DrawCircle(center, radius + 4.5f, fill with { A = 210 }, 16, 1.5f);
        }

        if (isSelected)
        {
            batch.DrawCircle(center, radius + 6.5f, new ColorRgba(255, 255, 255, 235), 16, 1.4f);
        }

        switch (icon)
        {
            case MapPinIconKind.Home:
                DrawHomePin(batch, center, radius, fill);
                break;
            case MapPinIconKind.Danger:
                DrawDangerPin(batch, center, radius, fill);
                break;
            case MapPinIconKind.Treasure:
                DrawDiamond(batch, center, radius * 0.95f, radius * 1.05f, fill, s_outline);
                batch.FillCircle(center, MathF.Max(1.4f, radius * 0.25f), new ColorRgba(255, 255, 255, 220), 8);
                break;
            case MapPinIconKind.Star:
                DrawDiamond(batch, center, radius * 0.45f, radius * 1.15f, fill, s_outline);
                DrawDiamond(batch, center, radius * 1.15f, radius * 0.45f, fill, s_outline);
                batch.FillCircle(center, MathF.Max(1.6f, radius * 0.32f), new ColorRgba(254, 240, 138, 255), 8);
                break;
            case MapPinIconKind.Target:
            default:
                DrawTargetPin(batch, center, radius, fill);
                break;
        }
    }

    /// <summary>Draws a directional navigation chevron pointing in unit vector <paramref name="direction"/>.</summary>
    public static void DrawDirectionArrow(GeometryBatch batch, Vector2 center, Vector2 direction, float size, ColorRgba fill)
    {
        Vector2 d = direction.LengthSquared() > 1e-6f ? Vector2.Normalize(direction) : new Vector2(0f, -1f);
        Vector2 side = new(-d.Y, d.X);

        Vector2 tip = center + (d * size);
        Vector2 leftWing = center - (d * (size * 0.62f)) + (side * (size * 0.76f));
        Vector2 rightWing = center - (d * (size * 0.62f)) - (side * (size * 0.76f));
        Vector2 notch = center - (d * (size * 0.24f));

        const float grow = 1.28f;
        batch.FillTriangle(center + ((tip - center) * grow), center + ((leftWing - center) * grow), center + ((notch - center) * grow), s_outline);
        batch.FillTriangle(center + ((tip - center) * grow), center + ((notch - center) * grow), center + ((rightWing - center) * grow), s_outline);

        batch.FillTriangle(tip, leftWing, notch, fill);
        batch.FillTriangle(tip, notch, rightWing, fill);
    }

    /// <summary>Draws a red X marker for the most recent death site.</summary>
    public static void DrawDeathMarker(GeometryBatch batch, Vector2 center, float radius)
    {
        float r = radius;
        Vector2 tl = new(center.X - r, center.Y - r);
        Vector2 tr = new(center.X + r, center.Y - r);
        Vector2 bl = new(center.X - r, center.Y + r);
        Vector2 br = new(center.X + r, center.Y + r);

        batch.DrawLine(tl, br, s_outline, 3.6f);
        batch.DrawLine(tr, bl, s_outline, 3.6f);
        batch.DrawLine(tl, br, s_dangerColor, 2.0f);
        batch.DrawLine(tr, bl, s_dangerColor, 2.0f);
    }

    /// <summary>Draws a Mountain Shrine diamond landmark.</summary>
    public static void DrawShrineMarker(GeometryBatch batch, Vector2 center, float radius)
    {
        DrawDiamond(batch, center, radius, radius * 1.15f, s_shrineColor, s_outline);
        batch.FillCircle(center, MathF.Max(1.3f, radius * 0.30f), s_bossRim, 8);
    }

    /// <summary>Draws a Cave Entrance arch landmark with a warm lantern glow inside the dark portal.</summary>
    public static void DrawCaveEntranceMarker(GeometryBatch batch, Vector2 center, float radius)
    {
        float r = radius;
        RectangleF baseOut = new(center.X - r - 1.2f, center.Y - (r * 0.1f), (r * 2f) + 2.4f, (r * 0.9f) + 1.3f);
        batch.FillCircle(new Vector2(center.X, center.Y - (r * 0.1f)), r + 1.2f, s_outline, 12);
        batch.FillRectangle(in baseOut, s_outline);

        RectangleF stoneBase = new(center.X - r, center.Y - (r * 0.1f), r * 2f, r * 0.85f);
        batch.FillCircle(new Vector2(center.X, center.Y - (r * 0.1f)), r, s_caveStoneColor, 12);
        batch.FillRectangle(in stoneBase, s_caveStoneColor);

        float innerR = r * 0.62f;
        RectangleF mouth = new(center.X - innerR, center.Y + (r * 0.05f), innerR * 2f, r * 0.7f);
        batch.FillCircle(new Vector2(center.X, center.Y + (r * 0.05f)), innerR, s_caveVoidColor, 10);
        batch.FillRectangle(in mouth, s_caveVoidColor);

        batch.FillCircle(new Vector2(center.X, center.Y + (r * 0.25f)), MathF.Max(1.2f, r * 0.26f), s_caveLanternColor, 8);
    }

    /// <summary>Draws a Cave Exit daylight beacon landmark with an upward ascent chevron.</summary>
    public static void DrawCaveExitMarker(GeometryBatch batch, Vector2 center, float radius)
    {
        batch.DrawCircle(center, radius + 1.8f, s_caveExitColor with { A = 190 }, 12, 1.2f);
        DrawDiamond(batch, center, radius, radius * 1.05f, s_caveExitColor, s_outline);
        Vector2 top = new(center.X, center.Y - (radius * 0.56f));
        Vector2 left = new(center.X - (radius * 0.45f), center.Y + (radius * 0.25f));
        Vector2 right = new(center.X + (radius * 0.45f), center.Y + (radius * 0.25f));
        batch.FillTriangle(top, left, right, s_caveExitCore);
    }

    /// <summary>Gets the roof colour of a village marker by settlement style.</summary>
    public static ColorRgba GetVillageColor(PointOfInterestKind type) =>
        GetVillageColor(MapLandmarkMapper.FromPointOfInterest(type));

    /// <summary>Gets the roof colour of a village marker by landmark kind.</summary>
    public static ColorRgba GetVillageColor(MapLandmarkKind type) => type switch
    {
        MapLandmarkKind.DesertVillage => s_desertVillage,
        MapLandmarkKind.SnowVillage => s_snowVillage,
        MapLandmarkKind.SwampVillage => s_swampVillage,
        MapLandmarkKind.None or MapLandmarkKind.RiverVillage or MapLandmarkKind.MountainShrine or MapLandmarkKind.CaveEntrance or MapLandmarkKind.CaveExit or _ => s_temperateVillage,
    };

    /// <summary>Draws a village marker: a small house tinted by settlement style.</summary>
    public static void DrawVillageMarker(GeometryBatch batch, Vector2 center, float radius, PointOfInterestKind type) =>
        DrawHomePin(batch, center, radius, GetVillageColor(type));

    /// <summary>Draws a village marker: a small house tinted by landmark kind.</summary>
    public static void DrawVillageMarker(GeometryBatch batch, Vector2 center, float radius, MapLandmarkKind type) =>
        DrawHomePin(batch, center, radius, GetVillageColor(type));

    /// <summary>Draws a trader marker: a gold coin.</summary>
    public static void DrawTraderMarker(GeometryBatch batch, Vector2 center, float radius)
    {
        batch.FillCircle(center, radius + 1.1f, s_outline, 12);
        batch.FillCircle(center, radius, s_traderColor, 12);
        batch.DrawCircle(center, radius * 0.55f, s_outline, 10, 1f);
    }

    /// <summary>Draws a blacksmith marker: a grey anvil block.</summary>
    public static void DrawSmithMarker(GeometryBatch batch, Vector2 center, float radius)
    {
        RectangleF outer = new(center.X - radius - 1.1f, center.Y - (radius * 0.55f) - 1.1f, (radius * 2f) + 2.2f, (radius * 1.1f) + 2.2f);
        batch.FillRectangle(in outer, s_outline);
        RectangleF top = new(center.X - radius, center.Y - (radius * 0.55f), radius * 2f, radius * 0.5f);
        batch.FillRectangle(in top, s_smithColor);
        RectangleF foot = new(center.X - (radius * 0.45f), center.Y - (radius * 0.05f), radius * 0.9f, radius * 0.6f);
        batch.FillRectangle(in foot, s_smithColor);
    }

    /// <summary>Draws an Elite monster marker (orange with bright rim).</summary>
    public static void DrawEliteMarker(GeometryBatch batch, Vector2 center, float radius)
    {
        batch.FillCircle(center, radius + 1.2f, s_outline, 10);
        batch.FillCircle(center, radius + 0.5f, s_bossRim, 10);
        batch.FillCircle(center, MathF.Max(1.8f, radius - 0.5f), s_eliteColor, 10);
    }

    /// <summary>Draws a Boss monster marker (larger crimson diamond + gold crown halo).</summary>
    public static void DrawBossMarker(GeometryBatch batch, Vector2 center, float radius)
    {
        batch.DrawCircle(center, radius + 2.2f, s_bossRim, 12, 1.3f);
        DrawDiamond(batch, center, radius, radius, s_bossColor, s_outline);
        batch.FillCircle(center, MathF.Max(1.5f, radius * 0.32f), s_bossRim, 8);
    }

    /// <summary>Draws the airship balloon: a round envelope over its basket.</summary>
    public static void DrawAirshipMarker(GeometryBatch batch, Vector2 center, float radius)
    {
        Vector2 envelope = new(center.X, center.Y - (radius * 0.3f));
        float basket = radius * 0.7f;
        RectangleF outline = new(center.X - (basket * 0.5f) - 1f, center.Y + (radius * 0.6f) - 1f, basket + 2f, (basket * 0.7f) + 2f);
        RectangleF fill = new(center.X - (basket * 0.5f), center.Y + (radius * 0.6f), basket, basket * 0.7f);
        batch.FillCircle(envelope, radius + 1.3f, s_outline, 14);
        batch.FillRectangle(in outline, s_outline);
        batch.FillCircle(envelope, radius, s_airshipColor, 14);
        batch.FillCircle(envelope, radius * 0.4f, s_airshipBand, 10);
        batch.FillRectangle(in fill, s_airshipBand);
    }

    /// <summary>Draws a replicated actor marker shared between the Minimap and expanded World Map.</summary>
    public static void DrawActorMarker(GeometryBatch batch, MinimapIconKind kind, Vector2 position, float scale = 1f)
    {
        switch (kind)
        {
            case MinimapIconKind.Shrine:
                DrawShrineMarker(batch, position, 4.6f * scale);
                break;
            case MinimapIconKind.Trader:
                DrawTraderMarker(batch, position, 2.6f * scale);
                break;
            case MinimapIconKind.WanderingTrader:
                batch.FillCircle(position, 4.4f * scale, s_outline, 12);
                batch.FillCircle(position, 3.4f * scale, s_wandererColor, 12);
                DrawTraderMarker(batch, position, 1.8f * scale);
                break;
            case MinimapIconKind.Blacksmith:
                DrawSmithMarker(batch, position, 2.8f * scale);
                break;
            case MinimapIconKind.Npc:
                batch.FillCircle(position, 2.2f * scale, s_npcColor, 8);
                break;
            case MinimapIconKind.Village:
                DrawVillageMarker(batch, position, 4.2f * scale, PointOfInterestKind.RiverVillage);
                break;
            case MinimapIconKind.Player:
                batch.FillCircle(position, 3.2f * scale, s_outline, 10);
                batch.FillCircle(position, 2.4f * scale, s_otherPlayerColor, 10);
                break;
            case MinimapIconKind.MonsterBoss:
                DrawBossMarker(batch, position, 4.5f * scale);
                break;
            case MinimapIconKind.MonsterElite:
                DrawEliteMarker(batch, position, 3.3f * scale);
                break;
            case MinimapIconKind.CaveEntrance:
                DrawCaveEntranceMarker(batch, position, 4.6f * scale);
                break;
            case MinimapIconKind.CaveExit:
                DrawCaveExitMarker(batch, position, 4.8f * scale);
                break;
            case MinimapIconKind.Airship:
                DrawAirshipMarker(batch, position, 5f * scale);
                break;
            case MinimapIconKind.Monster:
            default:
                batch.FillCircle(position, 2.8f * scale, s_outline, 8);
                batch.FillCircle(position, 2.1f * scale, s_monsterColor, 8);
                break;
        }
    }

    private static void DrawHomePin(GeometryBatch batch, Vector2 center, float radius, ColorRgba fill)
    {
        Vector2 roofTop = new(center.X, center.Y - radius);
        Vector2 roofLeft = new(center.X - (radius * 1.05f), center.Y - (radius * 0.05f));
        Vector2 roofRight = new(center.X + (radius * 1.05f), center.Y - (radius * 0.05f));
        float bodyW = radius * 1.32f;
        float bodyH = radius * 0.92f;
        RectangleF bodyOut = new(center.X - (bodyW * 0.5f) - 1.2f, center.Y - (radius * 0.1f), bodyW + 2.4f, bodyH + 1.4f);
        batch.FillRectangle(in bodyOut, s_outline);
        batch.FillTriangle(roofTop + new Vector2(0f, -1.6f), roofLeft + new Vector2(-1.6f, 0.8f), roofRight + new Vector2(1.6f, 0.8f), s_outline);
        RectangleF body = new(center.X - (bodyW * 0.5f), center.Y - (radius * 0.05f), bodyW, bodyH);
        batch.FillRectangle(in body, fill);
        batch.FillTriangle(roofTop, roofLeft, roofRight, fill);
    }

    private static void DrawDangerPin(GeometryBatch batch, Vector2 center, float radius, ColorRgba fill)
    {
        Vector2 top = new(center.X, center.Y - radius);
        Vector2 left = new(center.X - (radius * 0.96f), center.Y + (radius * 0.86f));
        Vector2 right = new(center.X + (radius * 0.96f), center.Y + (radius * 0.86f));
        batch.FillTriangle(top + new Vector2(0f, -1.7f), left + new Vector2(-1.7f, 1.3f), right + new Vector2(1.7f, 1.3f), s_outline);
        batch.FillTriangle(top, left, right, fill);
        batch.FillCircle(new Vector2(center.X, center.Y + (radius * 0.25f)), MathF.Max(1.6f, radius * 0.28f), s_outline, 8);
    }

    private static void DrawTargetPin(GeometryBatch batch, Vector2 center, float radius, ColorRgba fill)
    {
        Vector2 head = new(center.X, center.Y - (radius * 0.25f));
        Vector2 tip = new(center.X, center.Y + (radius * 1.05f));
        batch.FillTriangle(head + new Vector2(-(radius * 0.72f), 0f), head + new Vector2(radius * 0.72f, 0f), tip + new Vector2(0f, 1.4f), s_outline);
        batch.FillCircle(head, radius * 0.82f, s_outline, 12);
        batch.FillTriangle(head + new Vector2(-(radius * 0.56f), 0f), head + new Vector2(radius * 0.56f, 0f), tip, fill);
        batch.FillCircle(head, radius * 0.64f, fill, 12);
        batch.FillCircle(head, MathF.Max(1.5f, radius * 0.26f), s_outline, 8);
    }

    private static void DrawDiamond(GeometryBatch batch, Vector2 center, float halfW, float halfH, ColorRgba fill, ColorRgba outline)
    {
        Vector2 top = new(center.X, center.Y - halfH);
        Vector2 bottom = new(center.X, center.Y + halfH);
        Vector2 left = new(center.X - halfW, center.Y);
        Vector2 right = new(center.X + halfW, center.Y);

        Vector2 oTop = new(center.X, center.Y - halfH - 1.3f);
        Vector2 oBottom = new(center.X, center.Y + halfH + 1.3f);
        Vector2 oLeft = new(center.X - halfW - 1.3f, center.Y);
        Vector2 oRight = new(center.X + halfW + 1.3f, center.Y);

        batch.FillTriangle(oTop, oRight, oBottom, outline);
        batch.FillTriangle(oTop, oBottom, oLeft, outline);
        batch.FillTriangle(top, right, bottom, fill);
        batch.FillTriangle(top, bottom, left, fill);
    }
}
