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
/// Renders flickering flame and ember vector overlays plus dynamic <see cref="PointLight"/> illumination
/// for visible <see cref="StructureKind.StandingTorch"/> and <see cref="StructureKind.WallTorch"/> structures.
/// </summary>
internal static class TorchFlameRenderer
{
    private const float StandingTorchRadius = 176f;
    private const float WallTorchRadius = 164f;

    private static readonly ColorRgba s_glowInner = new(255, 168, 62, 130);
    private static readonly ColorRgba s_glowOuter = new(255, 120, 24, 0);
    private static readonly ColorRgba s_flameOuter = new(249, 115, 22, 235);
    private static readonly ColorRgba s_flameCore = new(254, 243, 199, 250);
    private static readonly ColorRgba s_emberColor = new(253, 224, 71, 225);
    private static readonly ColorRgba s_standingLight = new(255, 182, 92, 255);
    private static readonly ColorRgba s_wallLight = new(255, 176, 86, 255);

    /// <summary>Draws visible standing and wall torch flames and appends their point lights.</summary>
    public static void DrawVisibleTorches(
        GeometryBatch batch,
        ReadOnlySpan<(int Tx, int Ty)> standingTorches,
        ReadOnlySpan<(int Tx, int Ty)> wallTorches,
        List<PointLight> lights,
        float tileSize,
        float minX,
        float maxX,
        float minY,
        float maxY,
        float animTime,
        bool collectLights)
    {
        ArgumentNullException.ThrowIfNull(batch);
        ArgumentNullException.ThrowIfNull(lights);

        if (standingTorches.IsEmpty && wallTorches.IsEmpty)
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
        float tileScale = tileSize / 32f;

        DrawBucket(batch, lights, standingTorches, tileSize, tileScale, minTx, maxTx, minTy, maxTy, lightMinTx, lightMaxTx, lightMinTy, lightMaxTy, collectLights, animTime, -10f, 1f, StandingTorchRadius, s_standingLight, 0.88f);
        DrawBucket(batch, lights, wallTorches, tileSize, tileScale, minTx, maxTx, minTy, maxTy, lightMinTx, lightMaxTx, lightMinTy, lightMaxTy, collectLights, animTime, -8f, 0.85f, WallTorchRadius, s_wallLight, 0.84f);
    }

    private static void DrawBucket(
        GeometryBatch batch,
        List<PointLight> lights,
        ReadOnlySpan<(int Tx, int Ty)> positions,
        float tileSize,
        float tileScale,
        int minTx,
        int maxTx,
        int minTy,
        int maxTy,
        int lightMinTx,
        int lightMaxTx,
        int lightMinTy,
        int lightMaxTy,
        bool collectLights,
        float animTime,
        float flameOffsetY,
        float styleScale,
        float lightRadius,
        ColorRgba lightColor,
        float baseIntensity)
    {
        float scale = styleScale * tileScale;
        for (int i = 0; i < positions.Length; i++)
        {
            (int tx, int ty) = positions[i];
            bool inGeom = tx >= minTx && tx <= maxTx && ty >= minTy && ty <= maxTy;
            bool inLight = collectLights && tx >= lightMinTx && tx <= lightMaxTx && ty >= lightMinTy && ty <= lightMaxTy;
            if (!inGeom && !inLight)
            {
                continue;
            }

            Vector2 center = new((tx + 0.5f) * tileSize, (ty + 0.5f) * tileSize);
            float phase = (tx * 0.83f) + (ty * 1.37f);
            float flicker = 0.90f + (0.10f * MathF.Sin((animTime * 11.2f) + phase)) + (0.05f * MathF.Cos((animTime * 17.9f) + phase));
            Vector2 flamePos = center + new Vector2(0f, flameOffsetY * tileScale);

            if (inGeom)
            {
                float sway = MathF.Sin((animTime * 7.1f) + phase) * 1.5f * scale;
                batch.FillRadialGradient(flamePos, 15f * scale * flicker, s_glowInner, s_glowOuter, segments: 14);
                batch.FillCircle(flamePos, 3.6f * scale * flicker, s_flameOuter, segments: 10);
                batch.FillTriangle(
                    flamePos + new Vector2(-3.2f * scale * flicker, 0f),
                    flamePos + new Vector2(3.2f * scale * flicker, 0f),
                    flamePos + new Vector2(sway, -9.5f * scale * flicker),
                    s_flameOuter);
                batch.FillCircle(flamePos + new Vector2(sway * 0.25f, -1.6f * scale), 1.8f * scale * flicker, s_flameCore, segments: 8);

                for (int e = 0; e < 2; e++)
                {
                    float et = ((animTime * 1.55f) + (e * 0.5f) + phase) % 1.0f;
                    float ex = MathF.Sin((et * 8.5f) + e + phase) * 3.0f * scale;
                    float ey = (-3f * tileScale) - (et * 14f * scale);
                    byte ea = (byte)(s_emberColor.A * (1f - et));
                    float r = (1.2f - (et * 0.5f)) * scale;
                    batch.FillRectangle(new RectangleF(flamePos.X + ex - r, flamePos.Y + ey - r, r * 2f, r * 2f), s_emberColor with { A = ea });
                }
            }

            if (inLight)
            {
                lights.Add(new PointLight(flamePos, lightRadius * flicker, lightColor, baseIntensity * flicker));
            }
        }
    }
}
