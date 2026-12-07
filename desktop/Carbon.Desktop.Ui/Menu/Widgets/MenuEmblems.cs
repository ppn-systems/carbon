// Copyright (c) 2026 PPN Systems. All rights reserved.

using System.Numerics;
using Carbon.Desktop.Ui.Menu.Server;
using Carbon.Desktop.Ui.UiSkin;
using Carbon.Graphics.Batching.Common;
using Carbon.Graphics.Batching.Geometry;

namespace Carbon.Desktop.Ui.Menu.Widgets;

/// <summary>
/// Shared procedural vector emblems and status indicators drawn on browser cards (ADR-037, ADR-064).
/// </summary>
internal static class MenuEmblems
{
    private static readonly WorldEmblemPalette[] s_worldPalettes =
    [
        // 0: Skyhaven Azure
        new(
            new ColorRgba(56, 128, 206, 255),
            new ColorRgba(138, 202, 240, 255),
            new ColorRgba(255, 226, 134, 255),
            new ColorRgba(62, 108, 150, 255),
            new ColorRgba(56, 136, 84, 255),
            new ColorRgba(38, 100, 62, 255),
            new ColorRgba(44, 138, 186, 255),
            new ColorRgba(28, 86, 52, 255),
            false),
        // 1: Golden Dawn
        new(
            new ColorRgba(74, 102, 162, 255),
            new ColorRgba(224, 166, 124, 255),
            new ColorRgba(255, 232, 152, 255),
            new ColorRgba(92, 92, 134, 255),
            new ColorRgba(64, 126, 78, 255),
            new ColorRgba(44, 92, 56, 255),
            new ColorRgba(58, 124, 158, 255),
            new ColorRgba(34, 78, 48, 255),
            false),
        // 2: Sakura Twilight
        new(
            new ColorRgba(72, 82, 146, 255),
            new ColorRgba(214, 142, 176, 255),
            new ColorRgba(250, 238, 224, 255),
            new ColorRgba(102, 84, 136, 255),
            new ColorRgba(68, 132, 92, 255),
            new ColorRgba(44, 96, 66, 255),
            new ColorRgba(66, 126, 176, 255),
            new ColorRgba(224, 124, 168, 255),
            false),
        // 3: Sunset Amber
        new(
            new ColorRgba(52, 62, 120, 255),
            new ColorRgba(218, 122, 76, 255),
            new ColorRgba(255, 214, 110, 255),
            new ColorRgba(86, 66, 98, 255),
            new ColorRgba(58, 104, 68, 255),
            new ColorRgba(38, 74, 48, 255),
            new ColorRgba(48, 102, 138, 255),
            new ColorRgba(30, 62, 42, 255),
            false),
        // 4: Alpine Frost
        new(
            new ColorRgba(64, 108, 166, 255),
            new ColorRgba(168, 206, 234, 255),
            new ColorRgba(244, 248, 255, 255),
            new ColorRgba(102, 134, 164, 255),
            new ColorRgba(62, 122, 102, 255),
            new ColorRgba(40, 88, 76, 255),
            new ColorRgba(52, 128, 168, 255),
            new ColorRgba(32, 74, 64, 255),
            false),
        // 5: Starlit Night
        new(
            new ColorRgba(16, 24, 52, 255),
            new ColorRgba(44, 66, 118, 255),
            new ColorRgba(230, 240, 255, 255),
            new ColorRgba(34, 48, 86, 255),
            new ColorRgba(32, 76, 64, 255),
            new ColorRgba(20, 52, 46, 255),
            new ColorRgba(28, 66, 108, 255),
            new ColorRgba(18, 44, 38, 255),
            true),
    ];

    /// <summary>Draws a seed-derived atmospheric miniature landscape diorama emblem for a singleplayer world card.</summary>
    internal static void DrawWorldEmblem(GeometryBatch geometry, in RectangleF rect, ulong seed, bool selected = false)
    {
        ulong h = MixSeed(seed);
        ref readonly WorldEmblemPalette palette = ref s_worldPalettes[(int)(h % (ulong)s_worldPalettes.Length)];

        RectangleF inner = new(rect.X + 2f, rect.Y + 2f, rect.Width - 4f, rect.Height - 4f);
        float x = inner.X;
        float y = inner.Y;
        float w = inner.Width;
        float hPx = inner.Height;

        // 1. Sky gradient backdrop
        float skyH = hPx * 0.68f;
        FillVerticalGradient(geometry, x, y, w, skyH, palette.SkyTop, palette.SkyHorizon);

        // 2. Celestial body + glow / stars or soft cloud wisps
        float uSun = ((h >> 8) & 0xFFUL) / 255f;
        float uHeight = ((h >> 16) & 0xFFUL) / 255f;
        float sunFrac = 0.24f + (uSun * 0.52f);
        float sunX = x + (w * sunFrac);
        float sunY = y + (hPx * (0.21f + (uHeight * 0.14f)));
        geometry.FillRadialGradient(new Vector2(sunX, sunY), 12f, palette.Celestial.WithAlpha(88), palette.Celestial.WithAlpha(0), segments: 12);
        geometry.FillCircle(new Vector2(sunX, sunY), 4.2f, palette.Celestial, segments: 12);

        if (palette.IsNight)
        {
            ColorRgba starColor = new(226, 238, 255, 195);
            geometry.FillRectangle(new RectangleF(x + (w * 0.14f), y + (hPx * 0.14f), 1.5f, 1.5f), starColor);
            geometry.FillRectangle(new RectangleF(x + (w * 0.82f), y + (hPx * 0.16f), 1.5f, 1.5f), starColor);
            geometry.FillRectangle(new RectangleF(x + (w * 0.48f), y + (hPx * 0.10f), 1.2f, 1.2f), starColor.WithAlpha(155));
            geometry.FillRectangle(new RectangleF(x + (w * 0.68f), y + (hPx * 0.34f), 1.2f, 1.2f), starColor.WithAlpha(140));
        }
        else
        {
            ColorRgba cloudCore = ColorRgba.White.WithAlpha(76);
            ColorRgba cloudEdge = ColorRgba.White.WithAlpha(0);
            float cloudX = sunFrac > 0.5f ? x + (w * 0.26f) : x + (w * 0.72f);
            geometry.FillRadialGradient(new Vector2(cloudX, y + (hPx * 0.24f)), 9.5f, cloudCore, cloudEdge, segments: 10, scaleY: 0.38f);
            geometry.FillRadialGradient(new Vector2(sunX > x + (w * 0.5f) ? x + (w * 0.68f) : x + (w * 0.30f), y + (hPx * 0.40f)), 7.5f, cloudCore.WithAlpha(56), cloudEdge, segments: 10, scaleY: 0.36f);
        }

        // 3. Distant layered mountain silhouettes
        float horizonY = y + (hPx * 0.64f);
        float uRidge = ((h >> 24) & 0xFFUL) / 255f;
        float ridgeShift = (uRidge - 0.5f) * (w * 0.12f);
        geometry.FillTriangle(
            new Vector2(x, horizonY),
            new Vector2(x + (w * 0.28f) + ridgeShift, y + (hPx * 0.41f)),
            new Vector2(x + (w * 0.62f), horizonY),
            palette.Ridge);
        geometry.FillTriangle(
            new Vector2(x + (w * 0.40f), horizonY),
            new Vector2(x + (w * 0.76f) - (ridgeShift * 0.6f), y + (hPx * 0.45f)),
            new Vector2(x + w, horizonY),
            palette.Ridge.WithAlpha(220));

        // 4. Rolling foreground hills and water inlet
        float landY = y + (hPx * 0.62f);
        float shoreY = y + (hPx * 0.80f);
        FillVerticalGradient(geometry, x, landY, w, shoreY - landY, palette.LandTop, palette.LandBase);
        geometry.FillTriangle(
            new Vector2(x, landY),
            new Vector2(x + (w * 0.22f), landY - 3.5f),
            new Vector2(x + (w * 0.52f), landY),
            palette.LandTop);
        geometry.FillTriangle(
            new Vector2(x + (w * 0.52f), landY),
            new Vector2(x + (w * 0.80f), landY - 2.8f),
            new Vector2(x + w, landY),
            palette.LandTop);

        FillVerticalGradient(geometry, x, shoreY, w, y + hPx - shoreY, palette.Water, palette.Water.WithAlphaFactor(0.88f));
        geometry.FillRectangle(new RectangleF(x, shoreY, w, 1.2f), ColorRgba.White.WithAlpha(54));
        float glintX = x + ((sunX - x) * 0.75f);
        geometry.FillRectangle(new RectangleF(glintX, shoreY + 3.2f, 10f, 1.4f), palette.Celestial.WithAlpha(165));

        // 5. Miniature tree crowns on the opposite side from the sun/moon
        float treeBaseX = sunFrac > 0.5f ? x + (w * 0.18f) : x + (w * 0.66f);
        DrawMiniTree(geometry, treeBaseX, landY - 0.5f, 8.5f, palette.Foliage);
        DrawMiniTree(geometry, treeBaseX + 9f, landY + 0.8f, 6.8f, palette.Foliage);

        // 6. Specular glass rim + double bezel frame
        geometry.FillRectangle(new RectangleF(x, y, w, 1.4f), ColorRgba.White.WithAlpha(46));
        geometry.DrawRectangle(new RectangleF(x - 0.5f, y - 0.5f, w + 1f, hPx + 1f), UiPalette.BarRim, 1f);
        geometry.DrawRectangle(in rect, selected ? UiPalette.BorderActive : UiPalette.BorderOuter, 1.5f);
    }

    private static void DrawMiniTree(GeometryBatch geometry, float cx, float baseY, float height, ColorRgba color)
    {
        float halfW = height * 0.42f;
        geometry.FillTriangle(
            new Vector2(cx - halfW, baseY),
            new Vector2(cx, baseY - height),
            new Vector2(cx + halfW, baseY),
            color);
    }

    private static void FillVerticalGradient(GeometryBatch geometry, float x, float y, float w, float h, ColorRgba top, ColorRgba bottom)
    {
        Vector2 tl = new(x, y);
        Vector2 tr = new(x + w, y);
        Vector2 br = new(x + w, y + h);
        Vector2 bl = new(x, y + h);
        geometry.FillTriangle(tl, tr, br, top, top, bottom);
        geometry.FillTriangle(tl, br, bl, top, bottom, bottom);
    }

    private static ulong MixSeed(ulong seed)
    {
        ulong h = seed ^ 0x9E3779B97F4A7C15UL;
        h = (h ^ (h >> 30)) * 0xBF58476D1CE4E5B9UL;
        h = (h ^ (h >> 27)) * 0x94D049BB133111EBUL;
        return h ^ (h >> 31);
    }

    /// <summary>Draws 4-bar server latency/reachability signal bars on a multiplayer server card.</summary>
    internal static void DrawSignal(GeometryBatch geometry, in RectangleF card, ServerStatus status)
    {
        ColorRgba lit = status.Quality switch
        {
            ConnectionQuality.Poor => MenuPalette.ErrorText,
            ConnectionQuality.Fair => MenuPalette.WarningText,
            ConnectionQuality.Unknown => MenuPalette.MeterTrack,
            ConnectionQuality.Excellent or ConnectionQuality.Good => MenuPalette.SuccessText,
            _ => MenuPalette.MeterTrack,
        };
        float x = card.Right - 50f;
        float baseY = card.Y + (card.Height * 0.5f) + 10f;
        for (int bar = 0; bar < 4; bar++)
        {
            float h = 6f + (bar * 5f);
            geometry.FillRectangle(new RectangleF(x + (bar * 8f), baseY - h, 5f, h), bar < status.Bars ? lit : MenuPalette.MeterTrack);
        }

        if (status.Health == ServerHealth.Unreachable)
        {
            geometry.DrawLine(new Vector2(x - 2f, baseY - 20f), new Vector2(x + 31f, baseY + 1f), MenuPalette.ErrorText, 2f);
        }
    }

    private readonly record struct WorldEmblemPalette(
        ColorRgba SkyTop,
        ColorRgba SkyHorizon,
        ColorRgba Celestial,
        ColorRgba Ridge,
        ColorRgba LandTop,
        ColorRgba LandBase,
        ColorRgba Water,
        ColorRgba Foliage,
        bool IsNight);
}
