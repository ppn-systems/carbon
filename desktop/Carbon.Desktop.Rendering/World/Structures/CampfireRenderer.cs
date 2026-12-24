// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Collections.Generic;
using System.Numerics;
using Carbon.Desktop.Rendering.Atmospherics;
using Carbon.Graphics.Batching.Common;
using Carbon.Graphics.Batching.Geometry;
using Carbon.Maps.Building.Structures;

namespace Carbon.Desktop.Rendering.World.Structures;

/// <summary>
/// Renders animated flickering flames, warm ground glow, rising embers, smoke wisps, and dynamic
/// <see cref="PointLight"/> illumination for every visible <see cref="StructureKind.Campfire"/>.
/// </summary>
internal static class CampfireRenderer
{
    private static readonly ColorRgba s_glowInner = new(255, 162, 54, 155);
    private static readonly ColorRgba s_glowOuter = new(255, 120, 24, 0);
    private static readonly ColorRgba s_flameOuter = new(249, 115, 22, 240);
    private static readonly ColorRgba s_flameMid = new(251, 191, 36, 250);
    private static readonly ColorRgba s_flameCore = new(254, 249, 195, 255);
    private static readonly ColorRgba s_emberColor = new(253, 224, 71, 235);
    private static readonly ColorRgba s_smokeColor = new(215, 220, 230, 58);
    private static readonly ColorRgba s_lightColor = new(255, 174, 82, 255);

    /// <summary>Draws visible campfire flames, smoke, embers and appends their point lights.</summary>
    public static void DrawVisibleCampfires(
        GeometryBatch batch,
        ReadOnlySpan<(int Tx, int Ty)> campfires,
        List<PointLight> lights,
        float tileSize,
        float minX,
        float maxX,
        float minY,
        float maxY,
        float animTime,
        bool collectLights,
        bool drawGlow = true)
    {
        ArgumentNullException.ThrowIfNull(batch);
        ArgumentNullException.ThrowIfNull(lights);

        if (campfires.IsEmpty)
        {
            return;
        }

        int minTx = (int)MathF.Floor(minX / tileSize) - 1;
        int maxTx = (int)MathF.Ceiling(maxX / tileSize) + 1;
        int minTy = (int)MathF.Floor(minY / tileSize) - 1;
        int maxTy = (int)MathF.Ceiling(maxY / tileSize) + 2;
        int lightMinTx = minTx - 5;
        int lightMaxTx = maxTx + 5;
        int lightMinTy = minTy - 5;
        int lightMaxTy = maxTy + 4;

        for (int i = 0; i < campfires.Length; i++)
        {
            (int tx, int ty) = campfires[i];
            bool inGeom = tx >= minTx && tx <= maxTx && ty >= minTy && ty <= maxTy;
            bool inLight = collectLights && tx >= lightMinTx && tx <= lightMaxTx && ty >= lightMinTy && ty <= lightMaxTy;
            if (!inGeom && !inLight)
            {
                continue;
            }

            Vector2 center = new((tx + 0.5f) * tileSize, (ty + 0.5f) * tileSize);
            DrawCampfire(batch, lights, center, tx, ty, animTime, inGeom, inLight, drawGlow);
        }
    }

    private static void DrawCampfire(
        GeometryBatch batch,
        List<PointLight> lights,
        Vector2 center,
        int tx,
        int ty,
        float animTime,
        bool inGeom,
        bool inLight,
        bool drawGlow)
    {
        float phase = (tx * 0.73f) + (ty * 1.19f);
        float flicker = 0.88f + (0.12f * MathF.Sin((animTime * 11.5f) + phase)) + (0.06f * MathF.Cos((animTime * 18.7f) + phase));

        if (inGeom)
        {
            float sway = MathF.Sin((animTime * 6.4f) + phase) * 2.2f;

            if (drawGlow)
            {
                batch.FillRadialGradient(center + new Vector2(0f, -2f), 28f * flicker, s_glowInner, s_glowOuter, segments: 18);
            }

            DrawSmokeWisps(batch, center, animTime, phase);

            Vector2 basePos = center + new Vector2(0f, 1f);
            DrawFlameTongue(batch, basePos, 6.2f * flicker, sway, -16f * flicker, s_flameOuter, segments: 12);
            DrawFlameTongue(batch, basePos, 4.0f * flicker, sway * 0.7f, -12.5f * flicker, s_flameMid, segments: 10);
            batch.FillCircle(basePos + new Vector2(0f, -2.5f), 2.3f * flicker, s_flameCore, segments: 8);

            DrawRisingEmbers(batch, center, animTime, phase);
        }

        if (inLight)
        {
            lights.Add(new PointLight(center + new Vector2(0f, -4f), 155f * flicker, s_lightColor, 0.88f * flicker));
        }
    }

    private static void DrawSmokeWisps(GeometryBatch batch, Vector2 center, float animTime, float phase)
    {
        for (int s = 0; s < 2; s++)
        {
            float st = ((animTime * 0.55f) + (s * 0.5f) + (phase * 0.1f)) % 1.0f;
            float sx = MathF.Sin((st * 5f) + s + phase) * 4.5f;
            float sy = -10f - (st * 24f);
            byte sa = (byte)(s_smokeColor.A * (1f - st));
            batch.FillCircle(center + new Vector2(sx, sy), 3.0f + (st * 4.2f), s_smokeColor with { A = sa }, segments: 10);
        }
    }

    private static void DrawFlameTongue(
        GeometryBatch batch,
        Vector2 basePos,
        float halfWidth,
        float tipX,
        float tipY,
        ColorRgba color,
        int segments)
    {
        batch.FillCircle(basePos + new Vector2(0f, -2f), halfWidth, color, segments);
        batch.FillTriangle(
            basePos + new Vector2(-halfWidth, -2f),
            basePos + new Vector2(halfWidth, -2f),
            basePos + new Vector2(tipX, tipY),
            color);
    }

    private static void DrawRisingEmbers(GeometryBatch batch, Vector2 center, float animTime, float phase)
    {
        for (int e = 0; e < 3; e++)
        {
            float et = ((animTime * 1.45f) + (e * 0.33f) + phase) % 1.0f;
            float ex = MathF.Sin((et * 9f) + e + phase) * 4.5f;
            float ey = -5f - (et * 18f);
            byte ea = (byte)(s_emberColor.A * (1f - et));
            float r = 1.4f - (et * 0.6f);
            batch.FillRectangle(new RectangleF(center.X + ex - r, center.Y + ey - r, r * 2f, r * 2f), s_emberColor with { A = ea });
        }
    }
}
