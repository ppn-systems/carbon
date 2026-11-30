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

    private static readonly ColorRgba s_skyDeepBlue = new(26, 62, 130, 255);
    private static readonly ColorRgba s_skyMidAzure = new(56, 132, 224, 255);
    private static readonly ColorRgba s_skyOceanTeal = new(30, 88, 138, 255);
    private static readonly ColorRgba s_skyHorizonBlue = new(92, 168, 232, 255);
    private static readonly ColorRgba s_skyHorizonLight = new(148, 212, 252, 255);
    private static readonly ColorRgba s_skyMistAqua = new(118, 194, 168, 255);
    private static readonly ColorRgba s_skyLowerPale = new(174, 224, 248, 255);
    private static readonly ColorRgba s_skyCloudWash = new(224, 242, 254, 255);
    private static readonly ColorRgba s_skyLandWash = new(74, 152, 114, 255);
    private static readonly ColorRgba s_skyNightTop = new(8, 14, 38, 255);
    private static readonly ColorRgba s_skyNightMid = new(18, 30, 68, 255);
    private static readonly ColorRgba s_skyNightLow = new(28, 46, 86, 255);
    private static readonly ColorRgba s_skyDawnAmber = new(235, 138, 86, 255);
    private static readonly ColorRgba s_skyOvercast = new(66, 82, 102, 255);
    private static readonly ColorRgba s_sunGlow = new(255, 248, 214, 255);
    private static readonly ColorRgba s_moonGlow = new(206, 224, 255, 255);
    private static readonly ColorRgba s_starColor = new(238, 244, 255, 255);
    private static readonly ColorRgba s_continentBase = new(34, 94, 62, 255);
    private static readonly ColorRgba s_continentRidgeA = new(46, 125, 78, 255);
    private static readonly ColorRgba s_continentRidgeB = new(38, 110, 68, 255);
    private static readonly ColorRgba s_islandCliff = new(100, 116, 139, 255);
    private static readonly ColorRgba s_islandGrass = new(74, 168, 96, 255);
    private static readonly ColorRgba s_pillFill = new(12, 18, 34, 255);
    private static readonly ColorRgba s_pillBorder = new(245, 185, 52, 255);
    private static readonly ColorRgba s_captionText = new(252, 244, 214, 255);
    private static readonly ColorRgba s_captionOutline = new(8, 12, 22, 255);
    private static readonly ColorRgba s_windStreak = new(232, 246, 255, 255);
    private static readonly ColorRgba s_rainStreak = new(175, 210, 245, 255);

    public static void Render(
        GeometryBatch geometryBatch,
        SpriteBatch spriteBatch,
        BitmapFont font,
        Matrix4x4 screenProj,
        int viewportWidth,
        int viewportHeight,
        float remainingSeconds,
        bool ascending,
        float animTime,
        float hour = 12f,
        float nightFactor = 0f,
        float rainIntensity = 0f)
    {
        ArgumentNullException.ThrowIfNull(geometryBatch);
        ArgumentNullException.ThrowIfNull(spriteBatch);
        ArgumentNullException.ThrowIfNull(font);

        float progress = Math.Clamp(1f - (remainingSeconds / DurationSeconds), 0f, 1f);
        byte alpha = ComputeFadeAlpha(progress);
        if (alpha == 0)
        {
            return;
        }

        float night = Math.Clamp(nightFactor, 0f, 1f);
        float rain = Math.Clamp(rainIntensity, 0f, 1f);

        geometryBatch.Begin(screenProj);
        DrawSkyBackdrop(geometryBatch, viewportWidth, viewportHeight, progress, ascending, alpha, animTime, hour, night, rain);
        DrawDestinationReveal(geometryBatch, viewportWidth, viewportHeight, progress, ascending, alpha, night, rain);

        float dirSign = ascending ? 1f : -1f;
        DrawCloudLayer(geometryBatch, viewportWidth, viewportHeight, progress, dirSign, count: 9, speedPx: 340f + (rain * 140f), scaleBase: 1.15f, alpha: (byte)(alpha * 0.55f), seedOffset: 17u, night, rain);
        DrawWindStreaks(geometryBatch, viewportWidth, viewportHeight, progress, dirSign, (byte)(alpha * (0.40f + (rain * 0.25f))), rain);
        DrawAirshipInFlight(geometryBatch, viewportWidth, viewportHeight, progress, ascending, animTime, night, rain);
        DrawCloudLayer(geometryBatch, viewportWidth, viewportHeight, progress, dirSign, count: 6, speedPx: 620f + (rain * 180f), scaleBase: 1.55f, alpha: (byte)(alpha * 0.72f), seedOffset: 91u, night, rain);
        if (rain > 0.05f)
        {
            DrawRainStreaks(geometryBatch, viewportWidth, viewportHeight, animTime, (byte)(alpha * 0.65f * rain), rain);
        }

        RectangleF pill = DrawCaptionPillFrame(geometryBatch, font, viewportWidth, viewportHeight, ascending, alpha, out string caption);
        geometryBatch.End();

        spriteBatch.Begin(DepthSortMode.Immediate, transformMatrix: screenProj);
        NineSliceUiSkin.DrawCenteredText(spriteBatch, font, caption, pill, s_captionText with { A = alpha }, s_captionOutline with { A = alpha }, 1.05f);
        spriteBatch.End();
    }

    private static byte ComputeFadeAlpha(float progress)
    {
        float factor = progress < 0.10f
            ? progress / 0.10f
            : progress > 0.78f
                ? (1f - progress) / 0.22f
                : 1f;
        return (byte)Math.Clamp((int)(factor * 255f), 0, 255);
    }

    private static void DrawSkyBackdrop(
        GeometryBatch batch,
        int width,
        int height,
        float progress,
        bool ascending,
        byte alpha,
        float animTime,
        float hour,
        float night,
        float rain)
    {
        ColorRgba dayTop = ascending ? LerpColor(s_skyDeepBlue, s_skyMidAzure, progress) : LerpColor(s_skyMidAzure, s_skyOceanTeal, progress);
        ColorRgba dayMid = ascending ? LerpColor(s_skyHorizonBlue, s_skyHorizonLight, progress) : LerpColor(s_skyHorizonLight, s_skyMistAqua, progress);
        ColorRgba dayLow = ascending ? LerpColor(s_skyLowerPale, s_skyCloudWash, progress) : LerpColor(s_skyCloudWash, s_skyLandWash, progress);

        float dawnDusk = MathF.Max(
            Math.Clamp(1f - (MathF.Abs(hour - 6.3f) / 1.4f), 0f, 1f),
            Math.Clamp(1f - (MathF.Abs(hour - 18.4f) / 1.4f), 0f, 1f));
        dayMid = LerpColor(dayMid, s_skyDawnAmber, dawnDusk * 0.45f);
        dayLow = LerpColor(dayLow, s_skyDawnAmber, dawnDusk * 0.30f);

        ColorRgba topSky = LerpColor(LerpColor(dayTop, s_skyNightTop, night), s_skyOvercast, rain * 0.65f) with { A = alpha };
        ColorRgba midSky = LerpColor(LerpColor(dayMid, s_skyNightMid, night), s_skyOvercast, rain * 0.60f) with { A = alpha };
        ColorRgba lowSky = LerpColor(LerpColor(dayLow, s_skyNightLow, night), s_skyOvercast, rain * 0.50f) with { A = alpha };

        float halfH = height * 0.5f;
        batch.FillRectangle(new RectangleF(0f, 0f, width, halfH), topSky);
        batch.FillRectangle(new RectangleF(0f, halfH * 0.65f, width, halfH * 0.75f), midSky);
        batch.FillRectangle(new RectangleF(0f, halfH * 1.25f, width, height - (halfH * 1.25f)), lowSky);

        float skyClear = 1f - (rain * 0.85f);
        if (night > 0.25f && skyClear > 0.1f)
        {
            for (int i = 0; i < 24; i++)
            {
                uint h = SkyCloudRenderer.HashCell(i + 3, 5, 0x517CC1B7u);
                float sx = (h & 0xFFFu) / 4095f * width;
                float sy = ((h >> 12) & 0xFFFu) / 4095f * (height * 0.62f);
                float twinkle = 0.55f + (0.45f * MathF.Sin((animTime * 2.4f) + i));
                byte starAlpha = (byte)(alpha * night * skyClear * twinkle * 0.85f);
                batch.FillCircle(new Vector2(sx, sy), 1.1f + (i % 3 * 0.45f), s_starColor with { A = starAlpha }, segments: 6);
            }
        }

        Vector2 orbPos = new(width * 0.18f, height * 0.22f);
        ColorRgba orbGlow = LerpColor(s_sunGlow, s_moonGlow, night);
        byte orbAlpha = (byte)(alpha * (0.45f - (night * 0.12f)) * skyClear);
        batch.FillRadialGradient(orbPos, MathF.Min(width, height) * 0.28f, orbGlow with { A = orbAlpha }, orbGlow with { A = 0 }, segments: 24);
    }

    private static void DrawDestinationReveal(GeometryBatch batch, int width, int height, float progress, bool ascending, byte alpha, float night, float rain)
    {
        float revealFrac = Math.Clamp((progress - 0.35f) / 0.65f, 0f, 1f);
        if (revealFrac <= 0f)
        {
            return;
        }

        float dim = 1f - (night * 0.48f) - (rain * 0.22f);
        if (!ascending)
        {
            float landH = height * 0.22f * revealFrac;
            float landY = height - landH;
            batch.FillRectangle(new RectangleF(0f, landY, width, landH + 4f), DimColor(s_continentBase, dim) with { A = (byte)(alpha * 0.85f) });
            batch.FillRadialGradient(new Vector2(width * 0.25f, landY), width * 0.28f * revealFrac, DimColor(s_continentRidgeA, dim) with { A = (byte)(alpha * 0.85f) }, s_continentRidgeA with { A = 0 }, segments: 20, scaleY: 0.22f);
            batch.FillRadialGradient(new Vector2(width * 0.72f, landY + 6f), width * 0.32f * revealFrac, DimColor(s_continentRidgeB, dim) with { A = (byte)(alpha * 0.85f) }, s_continentRidgeB with { A = 0 }, segments: 20, scaleY: 0.22f);
            return;
        }

        Vector2 isleCenter = new(width * 0.5f, height * 0.14f * revealFrac);
        batch.FillRadialGradient(isleCenter + new Vector2(0f, 14f), 145f * revealFrac, DimColor(s_islandCliff, dim) with { A = (byte)(alpha * 0.85f) }, s_islandCliff with { A = 0 }, segments: 20, scaleY: 0.28f);
        batch.FillRadialGradient(isleCenter, 155f * revealFrac, DimColor(s_islandGrass, dim) with { A = (byte)(alpha * 0.92f) }, s_islandGrass with { A = 0 }, segments: 20, scaleY: 0.22f);
    }

    private static void DrawAirshipInFlight(GeometryBatch batch, int width, int height, float progress, bool ascending, float animTime, float night, float rain)
    {
        float ease = progress * progress * (3f - (2f * progress));
        float startY = ascending ? height * 0.72f : height * 0.34f;
        float endY = ascending ? height * 0.34f : height * 0.70f;
        float shipY = startY + ((endY - startY) * ease);
        float shipX = (width * 0.5f) + (MathF.Sin(progress * MathF.PI * (2.5f + (rain * 1.5f))) * (16f + (rain * 12f)));
        float shipScale = Math.Clamp(MathF.Min(width, height) / 420f, 1.45f, 2.2f);
        AirshipBalloonRenderer.DrawAirship(batch, lights: null, new Vector2(shipX, shipY), animTime, shipScale, drawMooring: false, night, rain);
    }

    private static RectangleF DrawCaptionPillFrame(
        GeometryBatch batch,
        BitmapFont font,
        int width,
        int height,
        bool ascending,
        byte alpha,
        out string caption)
    {
        caption = GameText.Get(ascending ? "interact.airship_ascending" : "interact.airship_descending");
        float textW = font.MeasureString(caption, TextLayoutOptions.Default, 1.05f).Width;
        float pillW = textW + 44f;
        RectangleF pill = new((width - pillW) * 0.5f, height - 72f, pillW, 34f);
        batch.FillRectangle(pill, s_pillFill with { A = (byte)(alpha * 0.80f) });
        batch.DrawRectangle(pill, s_pillBorder with { A = (byte)(alpha * 0.85f) }, 1.5f);
        return pill;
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
        uint seedOffset,
        float night,
        float rain)
    {
        float dim = 1f - (night * 0.52f) - (rain * 0.28f);
        ColorRgba shadow = DimColor(new ColorRgba(168, 206, 246, 255), dim) with { A = (byte)(alpha * 0.65f) };
        ColorRgba body = DimColor(new ColorRgba(244, 248, 255, 255), dim) with { A = alpha };
        ColorRgba bright = DimColor(new ColorRgba(255, 255, 255, 255), dim) with { A = Math.Min((byte)255, (byte)(alpha + 24)) };

        float wrapH = height + 240f;
        for (int i = 0; i < count; i++)
        {
            uint h = SkyCloudRenderer.HashCell(i + 1, 0, seedOffset);
            float x = (h & 0xFFFu) / 4095f * width;
            float baseY = ((h >> 12) & 0xFFFu) / 4095f * wrapH;
            float y = ((((baseY + (dirSign * progress * speedPx)) % wrapH) + wrapH) % wrapH) - 120f;
            float s = scaleBase * (0.8f + (((h >> 24) & 0xFu) * 0.04f));
            SkyCloudRenderer.DrawCloudPuff(batch, new Vector2(x, y), s, shadow, body, bright);
        }
    }

    private static void DrawWindStreaks(GeometryBatch batch, int width, int height, float progress, float dirSign, byte alpha, float rain)
    {
        ColorRgba streak = s_windStreak with { A = alpha };
        float wrapH = height + 180f;
        float speed = 920f + (rain * 380f);
        for (int i = 0; i < 18; i++)
        {
            uint h = SkyCloudRenderer.HashCell(i + 7, 1, 0x9E3779B9u);
            float x = (h & 0xFFFu) / 4095f * width;
            float baseY = ((h >> 12) & 0xFFFu) / 4095f * wrapH;
            float y = ((((baseY + (dirSign * progress * speed)) % wrapH) + wrapH) % wrapH) - 90f;
            float len = 34f + (i % 4 * 14f);
            batch.DrawLine(new Vector2(x, y), new Vector2(x, y + len), streak, 1.5f);
        }
    }

    private static void DrawRainStreaks(GeometryBatch batch, int width, int height, float animTime, byte alpha, float rain)
    {
        ColorRgba drop = s_rainStreak with { A = alpha };
        int count = 24 + (int)(rain * 36f);
        float wrapH = height + 120f;
        for (int i = 0; i < count; i++)
        {
            uint h = SkyCloudRenderer.HashCell(i + 13, 3, 0x85EBCA6Bu);
            float x = (((h & 0xFFFu) / 4095f * width) + (animTime * 210f)) % width;
            float baseY = ((h >> 12) & 0xFFFu) / 4095f * wrapH;
            float y = ((baseY + (animTime * 960f)) % wrapH) - 60f;
            batch.DrawLine(new Vector2(x, y), new Vector2(x + 6f, y + 26f), drop, 1.25f);
        }
    }

    private static ColorRgba DimColor(ColorRgba c, float factor)
    {
        float f = Math.Clamp(factor, 0.15f, 1f);
        return new((byte)(c.R * f), (byte)(c.G * f), (byte)(c.B * f), c.A);
    }

    private static ColorRgba LerpColor(ColorRgba a, ColorRgba b, float t) => new(
        (byte)(a.R + ((b.R - a.R) * t)),
        (byte)(a.G + ((b.G - a.G) * t)),
        (byte)(a.B + ((b.B - a.B) * t)),
        (byte)(a.A + ((b.A - a.A) * t)));
}
