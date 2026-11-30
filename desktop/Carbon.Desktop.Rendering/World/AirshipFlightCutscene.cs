// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Numerics;
using Carbon.Desktop.Abstractions.Localization;
using Carbon.Desktop.Rendering.UiSkin;
using Carbon.Graphics.Batching;
using Carbon.Graphics.Batching.Common;
using Carbon.Graphics.Batching.Geometry;
using Carbon.Graphics.Batching.Sprites;
using Carbon.Graphics.Fonts.Layout;
using Carbon.Graphics.Fonts.Rendering;

namespace Carbon.Desktop.Rendering.World;

/// <summary>
/// Full-screen animated sky-voyage cutscene played when boarding the airship between Skyhaven and the Overworld
/// (ADR-050): multi-layer parallax clouds, wind streaks, destination horizon reveal, and the ornate airship rising
/// or descending smoothly.
/// </summary>
internal static class AirshipFlightCutscene
{
    public const float DurationSeconds = 2.15f;

    public static void Render(
        GeometryBatch geometryBatch,
        SpriteBatch spriteBatch,
        BitmapFont font,
        Matrix4x4 screenProj,
        int viewportWidth,
        int viewportHeight,
        float remainingSeconds,
        bool ascending,
        float animTime)
    {
        float progress = Math.Clamp(1f - (remainingSeconds / DurationSeconds), 0f, 1f);

        // Smooth fade-in (first 10%) and fade-out (last 22%) so the destination world reveals cleanly.
        float alpha = progress < 0.10f
            ? progress / 0.10f
            : progress > 0.78f
                ? (1f - progress) / 0.22f
                : 1f;
        byte a = (byte)Math.Clamp((int)(alpha * 255f), 0, 255);
        if (a == 0)
        {
            return;
        }

        geometryBatch.Begin(screenProj);

        // 1. Multi-band sky gradient backdrop.
        ColorRgba topSky = ascending
            ? LerpColor(new ColorRgba(26, 62, 130, a), new ColorRgba(56, 132, 224, a), progress)
            : LerpColor(new ColorRgba(56, 132, 224, a), new ColorRgba(30, 88, 138, a), progress);
        ColorRgba midSky = ascending
            ? LerpColor(new ColorRgba(92, 168, 232, a), new ColorRgba(148, 212, 252, a), progress)
            : LerpColor(new ColorRgba(148, 212, 252, a), new ColorRgba(118, 194, 168, a), progress);
        ColorRgba lowSky = ascending
            ? LerpColor(new ColorRgba(174, 224, 248, a), new ColorRgba(224, 242, 254, a), progress)
            : LerpColor(new ColorRgba(224, 242, 254, a), new ColorRgba(74, 152, 114, a), progress);

        float halfH = viewportHeight * 0.5f;
        geometryBatch.FillRectangle(new RectangleF(0f, 0f, viewportWidth, halfH), topSky);
        geometryBatch.FillRectangle(new RectangleF(0f, halfH * 0.65f, viewportWidth, halfH * 0.75f), midSky);
        geometryBatch.FillRectangle(new RectangleF(0f, halfH * 1.25f, viewportWidth, viewportHeight - (halfH * 1.25f)), lowSky);

        // Warm sun glow in upper-left sky.
        Vector2 sunPos = new(viewportWidth * 0.18f, viewportHeight * 0.22f);
        geometryBatch.FillRadialGradient(
            sunPos,
            MathF.Min(viewportWidth, viewportHeight) * 0.28f,
            new ColorRgba(255, 248, 214, (byte)(a * 0.45f)),
            new ColorRgba(255, 248, 214, 0),
            segments: 24);

        // 2. Destination silhouette reveal (floating Skyhaven above when ascending; green continent below when descending).
        float revealFrac = Math.Clamp((progress - 0.35f) / 0.65f, 0f, 1f);
        if (!ascending && revealFrac > 0f)
        {
            float landH = viewportHeight * 0.22f * revealFrac;
            float landY = viewportHeight - landH;
            geometryBatch.FillRectangle(new RectangleF(0f, landY, viewportWidth, landH + 4f), new ColorRgba(34, 94, 62, (byte)(a * 0.85f)));
            geometryBatch.FillRadialGradient(new Vector2(viewportWidth * 0.25f, landY), viewportWidth * 0.28f * revealFrac, new ColorRgba(46, 125, 78, (byte)(a * 0.85f)), new ColorRgba(46, 125, 78, 0), segments: 20, scaleY: 0.22f);
            geometryBatch.FillRadialGradient(new Vector2(viewportWidth * 0.72f, landY + 6f), viewportWidth * 0.32f * revealFrac, new ColorRgba(38, 110, 68, (byte)(a * 0.85f)), new ColorRgba(38, 110, 68, 0), segments: 20, scaleY: 0.22f);
        }
        else if (ascending && revealFrac > 0f)
        {
            float isleY = viewportHeight * 0.14f * revealFrac;
            Vector2 isleCenter = new(viewportWidth * 0.5f, isleY);
            geometryBatch.FillRadialGradient(isleCenter + new Vector2(0f, 14f), 145f * revealFrac, new ColorRgba(100, 116, 139, (byte)(a * 0.85f)), new ColorRgba(100, 116, 139, 0), segments: 20, scaleY: 0.28f);
            geometryBatch.FillRadialGradient(isleCenter, 155f * revealFrac, new ColorRgba(74, 168, 96, (byte)(a * 0.92f)), new ColorRgba(74, 168, 96, 0), segments: 20, scaleY: 0.22f);
        }

        // 3. Background & mid-ground parallax clouds rushing past.
        float dirSign = ascending ? 1f : -1f; // Clouds move down when ascending, up when descending.
        DrawCloudLayer(geometryBatch, viewportWidth, viewportHeight, progress, dirSign, count: 9, speedPx: 340f, scaleBase: 1.15f, alpha: (byte)(a * 0.55f), seedOffset: 17u);
        DrawWindStreaks(geometryBatch, viewportWidth, viewportHeight, progress, dirSign, (byte)(a * 0.40f));

        // 4. Ornate Airship descending or ascending smoothly in the center.
        float ease = progress * progress * (3f - (2f * progress));
        float startY = ascending ? viewportHeight * 0.72f : viewportHeight * 0.34f;
        float endY = ascending ? viewportHeight * 0.34f : viewportHeight * 0.70f;
        float shipY = startY + ((endY - startY) * ease);
        float shipX = (viewportWidth * 0.5f) + (MathF.Sin(progress * MathF.PI * 2.5f) * 16f);
        float shipScale = Math.Clamp(MathF.Min(viewportWidth, viewportHeight) / 420f, 1.45f, 2.2f);
        AirshipBalloonRenderer.DrawAirship(geometryBatch, lights: null, new Vector2(shipX, shipY), animTime, shipScale, drawMooring: false);

        // 5. Foreground wispy clouds passing over/around the airship.
        DrawCloudLayer(geometryBatch, viewportWidth, viewportHeight, progress, dirSign, count: 6, speedPx: 620f, scaleBase: 1.55f, alpha: (byte)(a * 0.72f), seedOffset: 91u);

        // 6. Subtle caption pill at bottom-center.
        string caption = GameText.Get(ascending ? "interact.airship_ascending" : "interact.airship_descending");
        float textW = font.MeasureString(caption, TextLayoutOptions.Default, 1.05f).Width;
        float pillW = textW + 44f;
        float pillH = 34f;
        RectangleF pill = new((viewportWidth - pillW) * 0.5f, viewportHeight - 72f, pillW, pillH);
        geometryBatch.FillRectangle(pill, new ColorRgba(12, 18, 34, (byte)(a * 0.80f)));
        geometryBatch.DrawRectangle(pill, new ColorRgba(245, 185, 52, (byte)(a * 0.85f)), 1.5f);
        geometryBatch.End();

        spriteBatch.Begin(DepthSortMode.Immediate, transformMatrix: screenProj);
        CarbonUiSkin.DrawCenteredText(
            spriteBatch,
            font,
            caption,
            pill,
            new ColorRgba(252, 244, 214, a),
            new ColorRgba(8, 12, 22, a),
            1.05f);
        spriteBatch.End();
    }

    private static void DrawCloudLayer(
        GeometryBatch batch,
        int width,
        int height,
        float progress,
        float dirSign,
        int count,
        float speedPx,
        float scaleBase,
        byte alpha,
        uint seedOffset)
    {
        ColorRgba shadow = new(168, 206, 246, (byte)(alpha * 0.65f));
        ColorRgba body = new(244, 248, 255, alpha);
        ColorRgba bright = new(255, 255, 255, Math.Min((byte)255, (byte)(alpha + 24)));

        float wrapH = height + 240f;
        for (int i = 0; i < count; i++)
        {
            uint h = ((uint)(i + 1) * 73856093u) ^ (seedOffset * 19349663u);
            h ^= h >> 16;
            h *= 0x85EBCA6Bu;
            float x = (h & 0xFFFu) / 4095f * width;
            float baseY = ((h >> 12) & 0xFFFu) / 4095f * wrapH;
            float y = ((((baseY + (dirSign * progress * speedPx)) % wrapH) + wrapH) % wrapH) - 120f;
            float s = scaleBase * (0.8f + (((h >> 24) & 0xFu) * 0.04f));

            Vector2 c = new(x, y);
            batch.FillCircle(c + (new Vector2(6f, 12f) * s), 28f * s, shadow, segments: 14);
            batch.FillCircle(c + (new Vector2(-24f, 6f) * s), 22f * s, body, segments: 14);
            batch.FillCircle(c + (new Vector2(26f, 6f) * s), 20f * s, body, segments: 14);
            batch.FillCircle(c, 26f * s, body, segments: 16);
            batch.FillCircle(c + (new Vector2(-6f, -6f) * s), 18f * s, bright, segments: 14);
        }
    }

    private static void DrawWindStreaks(GeometryBatch batch, int width, int height, float progress, float dirSign, byte alpha)
    {
        ColorRgba streak = new(232, 246, 255, alpha);
        float wrapH = height + 180f;
        for (int i = 0; i < 18; i++)
        {
            uint h = (uint)(i + 7) * 2654435761u;
            float x = (h & 0xFFFu) / 4095f * width;
            float baseY = ((h >> 12) & 0xFFFu) / 4095f * wrapH;
            float y = ((((baseY + (dirSign * progress * 920f)) % wrapH) + wrapH) % wrapH) - 90f;
            float len = 34f + (i % 4 * 14f);
            batch.DrawLine(new Vector2(x, y), new Vector2(x, y + len), streak, 1.5f);
        }
    }

    private static ColorRgba LerpColor(ColorRgba a, ColorRgba b, float t) => new(
        (byte)(a.R + ((b.R - a.R) * t)),
        (byte)(a.G + ((b.G - a.G) * t)),
        (byte)(a.B + ((b.B - a.B) * t)),
        (byte)(a.A + ((b.A - a.A) * t)));
}
