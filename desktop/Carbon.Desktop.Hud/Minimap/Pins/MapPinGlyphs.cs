// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Numerics;
using Carbon.Graphics.Batching.Common;
using Carbon.Graphics.Batching.Geometry;

namespace Carbon.Desktop.Hud.Minimap.Pins;

/// <summary>
/// Crisp vector-geometry glyphs of what the player put or lost on a map: waypoints, navigation arrows and the death mark.
/// </summary>
internal static class MapPinGlyphs
{
    private static readonly ColorRgba s_outline = new(12, 16, 24, 248);
    private static readonly ColorRgba s_targetColor = new(245, 196, 66, 255);
    private static readonly ColorRgba s_homeColor = new(74, 222, 128, 255);
    private static readonly ColorRgba s_dangerColor = new(248, 82, 82, 255);
    private static readonly ColorRgba s_treasureColor = new(56, 214, 244, 255);
    private static readonly ColorRgba s_starColor = new(196, 148, 255, 255);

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
                GlyphShapes.Diamond(batch, center, radius * 0.95f, radius * 1.05f, fill, s_outline);
                batch.FillCircle(center, MathF.Max(1.4f, radius * 0.25f), new ColorRgba(255, 255, 255, 220), 8);
                break;
            case MapPinIconKind.Star:
                GlyphShapes.Diamond(batch, center, radius * 0.45f, radius * 1.15f, fill, s_outline);
                GlyphShapes.Diamond(batch, center, radius * 1.15f, radius * 0.45f, fill, s_outline);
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
}
