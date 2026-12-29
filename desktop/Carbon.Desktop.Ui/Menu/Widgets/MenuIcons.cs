// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Numerics;
using Carbon.Graphics.Batching.Common;
using Carbon.Graphics.Batching.Geometry;

namespace Carbon.Desktop.Ui.Menu.Widgets;

/// <summary>
/// Small vector icons of the account menus (field icons, show-password eye, validation marks). Drawn with
/// <see cref="GeometryBatch"/> primitives only: no textures, no allocation.
/// </summary>
internal static class MenuIcons
{
    /// <summary>Draws a field icon centred on <paramref name="c"/>, about 16 px tall.</summary>
    public static void DrawField(GeometryBatch batch, MenuFieldIcon icon, Vector2 c, ColorRgba color)
    {
        switch (icon)
        {
            case MenuFieldIcon.User:
                batch.FillCircle(c + new Vector2(0f, -4f), 3.6f, color, segments: 12);
                batch.FillTriangle(c + new Vector2(-7f, 8f), c + new Vector2(0f, 0f), c + new Vector2(7f, 8f), color);
                batch.FillRectangle(new RectangleF(c.X - 5f, c.Y + 2f, 10f, 6f), color);
                break;
            case MenuFieldIcon.Lock:
                batch.DrawCircle(c + new Vector2(0f, -2f), 4.2f, color, segments: 12, thickness: 2f);
                batch.FillRectangle(new RectangleF(c.X - 6f, c.Y - 1f, 12f, 9f), color);
                break;
            case MenuFieldIcon.Globe:
                DrawLanguageGlobe(batch, c, 7.5f, color);
                break;
            case MenuFieldIcon.Character:
                batch.DrawLine(c + new Vector2(-6f, 7f), c + new Vector2(6f, -7f), color, 2.5f);
                batch.DrawLine(c + new Vector2(-6f, 1f), c + new Vector2(0f, 7f), color, 2f);
                break;
            case MenuFieldIcon.Search:
                batch.DrawCircle(c + new Vector2(-2f, -2f), 5f, color, segments: 16, thickness: 2f);
                batch.DrawLine(c + new Vector2(1.5f, 1.5f), c + new Vector2(6.5f, 6.5f), color, 2.5f);
                break;
            case MenuFieldIcon.None:
            default:
                break;
        }
    }

    /// <summary>Draws the show-password eye; <paramref name="revealed"/> draws it open, otherwise struck through.</summary>
    public static void DrawEye(GeometryBatch batch, Vector2 c, bool revealed, ColorRgba color)
    {
        ReadOnlySpan<Vector2> lid =
        [
            c + new Vector2(-9f, 0f),
            c + new Vector2(-4f, -5f),
            c + new Vector2(4f, -5f),
            c + new Vector2(9f, 0f),
            c + new Vector2(4f, 5f),
            c + new Vector2(-4f, 5f),
        ];
        for (int i = 0; i < lid.Length; i++)
        {
            batch.DrawLine(lid[i], lid[(i + 1) % lid.Length], color, 1.6f);
        }

        batch.FillCircle(c, 2.6f, color, segments: 10);
        if (!revealed)
        {
            batch.DrawLine(c + new Vector2(-8f, 7f), c + new Vector2(8f, -7f), color, 2f);
        }
    }

    /// <summary>Draws a die showing five, about 20 px across (draw a new number).</summary>
    public static void DrawDie(GeometryBatch batch, Vector2 c, ColorRgba color)
    {
        RectangleF face = new(c.X - 10f, c.Y - 10f, 20f, 20f);
        batch.DrawRectangle(in face, color, 2f);
        ReadOnlySpan<Vector2> pips = [new(-4.5f, -4.5f), new(4.5f, -4.5f), Vector2.Zero, new(-4.5f, 4.5f), new(4.5f, 4.5f)];
        foreach (Vector2 pip in pips)
        {
            batch.FillCircle(c + pip, 2.1f, color, segments: 10);
        }
    }

    /// <summary>Draws a check mark (valid field).</summary>
    public static void DrawCheck(GeometryBatch batch, Vector2 c, ColorRgba color)
    {
        batch.DrawLine(c + new Vector2(-6f, 0f), c + new Vector2(-2f, 5f), color, 2.5f);
        batch.DrawLine(c + new Vector2(-2f, 5f), c + new Vector2(6f, -5f), color, 2.5f);
    }

    /// <summary>Draws a round "!" badge (inline error).</summary>
    public static void DrawAlert(GeometryBatch batch, Vector2 c, ColorRgba color)
    {
        batch.FillCircle(c, 6f, color, segments: 14);
        ColorRgba ink = new(20, 12, 14, 255);
        batch.FillRectangle(new RectangleF(c.X - 1f, c.Y - 4f, 2f, 5f), ink);
        batch.FillRectangle(new RectangleF(c.X - 1f, c.Y + 2f, 2f, 2f), ink);
    }

    /// <summary>Draws the caps-lock glyph: an up arrow over a bar.</summary>
    public static void DrawCapsLock(GeometryBatch batch, Vector2 c, ColorRgba color)
    {
        batch.FillTriangle(c + new Vector2(-6f, 0f), c + new Vector2(0f, -7f), c + new Vector2(6f, 0f), color);
        batch.FillRectangle(new RectangleF(c.X - 2.5f, c.Y, 5f, 3f), color);
        batch.FillRectangle(new RectangleF(c.X - 5f, c.Y + 5f, 10f, 2f), color);
    }

    /// <summary>Draws a ring of dots turning with <paramref name="time"/> (busy spinner).</summary>
    public static void DrawSpinner(GeometryBatch batch, Vector2 c, float radius, float time, ColorRgba color)
    {
        const int dots = 8;
        float head = time * 10f;
        for (int i = 0; i < dots; i++)
        {
            float angle = i * MathF.Tau / dots;
            float age = (((head - i) % dots) + dots) % dots;
            float alpha = 1f - (age / dots);
            Vector2 p = c + new Vector2(MathF.Cos(angle) * radius, MathF.Sin(angle) * radius);
            batch.FillCircle(p, 1.8f, color.WithAlphaFactor(0.25f + (alpha * 0.75f)), segments: 6);
        }
    }

    /// <summary>Draws a clean spherical globe icon for language selection centred on <paramref name="c"/>.</summary>
    public static void DrawLanguageGlobe(GeometryBatch batch, Vector2 c, float radius, ColorRgba color)
    {
        float stroke = MathF.Max(1.6f, radius * 0.155f);
        float innerStroke = MathF.Max(1.25f, stroke * 0.78f);
        batch.FillCircle(c, radius, color.WithAlphaFactor(0.14f), segments: 24);
        batch.DrawCircle(c, radius, color, segments: 28, thickness: stroke);

        // Curved vertical meridian ellipse
        const int meridianSegments = 20;
        float rx = radius * 0.48f;
        for (int i = 0; i < meridianSegments; i++)
        {
            float a0 = i * MathF.Tau / meridianSegments;
            float a1 = (i + 1) * MathF.Tau / meridianSegments;
            Vector2 p0 = c + new Vector2(MathF.Cos(a0) * rx, MathF.Sin(a0) * radius);
            Vector2 p1 = c + new Vector2(MathF.Cos(a1) * rx, MathF.Sin(a1) * radius);
            batch.DrawLine(p0, p1, color, innerStroke);
        }

        // Equator
        batch.DrawLine(c + new Vector2(-radius, 0f), c + new Vector2(radius, 0f), color, innerStroke);

        // Upper and lower curved latitude parallels
        float yLat = radius * 0.48f;
        float xLat = MathF.Sqrt((radius * radius) - (yLat * yLat));
        float bulge = radius * 0.12f;
        const int latSegments = 8;
        for (int sign = -1; sign <= 1; sign += 2)
        {
            float baseY = sign * yLat;
            float curveDir = -sign * bulge;
            for (int i = 0; i < latSegments; i++)
            {
                float t0 = (i / (float)latSegments * 2f) - 1f;
                float t1 = ((i + 1) / (float)latSegments * 2f) - 1f;
                Vector2 p0 = c + new Vector2(t0 * xLat, baseY + ((1f - (t0 * t0)) * curveDir));
                Vector2 p1 = c + new Vector2(t1 * xLat, baseY + ((1f - (t1 * t1)) * curveDir));
                batch.DrawLine(p0, p1, color, innerStroke);
            }
        }
    }

    /// <summary>Draws a clean hero silhouette badge for skin/profile customization centred on <paramref name="c"/>.</summary>
    public static void DrawProfileIcon(GeometryBatch batch, Vector2 c, float radius, ColorRgba color)
    {
        float stroke = MathF.Max(1.6f, radius * 0.155f);
        batch.FillCircle(c, radius, color.WithAlphaFactor(0.14f), segments: 24);
        batch.DrawCircle(c, radius, color, segments: 28, thickness: stroke);

        // Hero head + curved shoulders inside the medallion
        float headR = radius * 0.30f;
        batch.FillCircle(c + new Vector2(0f, -radius * 0.24f), headR, color, segments: 14);

        const int arcSegments = 10;
        float shoulderW = radius * 0.62f;
        float baseY = radius * 0.56f;
        float liftY = radius * 0.42f;
        for (int i = 0; i < arcSegments; i++)
        {
            float t0 = (i / (float)arcSegments * 2f) - 1f;
            float t1 = ((i + 1) / (float)arcSegments * 2f) - 1f;
            Vector2 p0 = c + new Vector2(t0 * shoulderW, baseY - ((1f - (t0 * t0)) * liftY));
            Vector2 p1 = c + new Vector2(t1 * shoulderW, baseY - ((1f - (t1 * t1)) * liftY));
            batch.FillTriangle(c + new Vector2(0f, baseY), p0, p1, color);
        }
    }

    /// <summary>Draws a small diamond (panel header ornament).</summary>
    public static void DrawDiamond(GeometryBatch batch, Vector2 c, float r, ColorRgba color)
    {
        batch.FillTriangle(c + new Vector2(-r, 0f), c + new Vector2(0f, -r), c + new Vector2(r, 0f), color);
        batch.FillTriangle(c + new Vector2(-r, 0f), c + new Vector2(r, 0f), c + new Vector2(0f, r), color);
    }
}
