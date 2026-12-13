// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Collections.Generic;
using System.Numerics;
using Carbon.Desktop.Rendering.Atmospherics;
using Carbon.Graphics.Batching.Common;
using Carbon.Graphics.Batching.Geometry;
using Carbon.Maps.Building;
using Carbon.Maps.Building.Structures;
using Carbon.Maps.Streaming;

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
        ChunkWorld2D chunkWorld,
        List<PointLight> lights,
        float tileSize,
        float minX,
        float maxX,
        float minY,
        float maxY,
        float animTime)
    {
        ArgumentNullException.ThrowIfNull(batch);
        ArgumentNullException.ThrowIfNull(chunkWorld);
        ArgumentNullException.ThrowIfNull(lights);

        BuildingGrid buildings = chunkWorld.Buildings;
        if (buildings.StructureCount == 0)
        {
            return;
        }

        int minTx = (int)MathF.Floor(minX / tileSize) - 1;
        int maxTx = (int)MathF.Ceiling(maxX / tileSize) + 1;
        int minTy = (int)MathF.Floor(minY / tileSize) - 1;
        int maxTy = (int)MathF.Ceiling(maxY / tileSize) + 2;
        float tileScale = tileSize / 32f;

        VisibleStructureEffectIndex snapshot = VisibleStructureEffectIndex.GetSnapshot(buildings);
        DrawBucket(batch, lights, snapshot.StandingTorches, tileSize, tileScale, minTx, maxTx, minTy, maxTy, animTime, -10f, 1f, StandingTorchRadius, s_standingLight, 0.88f);
        DrawBucket(batch, lights, snapshot.WallTorches, tileSize, tileScale, minTx, maxTx, minTy, maxTy, animTime, -8f, 0.85f, WallTorchRadius, s_wallLight, 0.84f);
    }

    private static void DrawBucket(
        GeometryBatch batch,
        List<PointLight> lights,
        IReadOnlyList<(int Tx, int Ty)> positions,
        float tileSize,
        float tileScale,
        int minTx,
        int maxTx,
        int minTy,
        int maxTy,
        float animTime,
        float flameOffsetY,
        float styleScale,
        float lightRadius,
        ColorRgba lightColor,
        float baseIntensity)
    {
        float scale = styleScale * tileScale;
        for (int i = 0; i < positions.Count; i++)
        {
            (int tx, int ty) = positions[i];
            if (tx < minTx || tx > maxTx || ty < minTy || ty > maxTy)
            {
                continue;
            }

            Vector2 center = new((tx + 0.5f) * tileSize, (ty + 0.5f) * tileSize);
            float phase = (tx * 0.83f) + (ty * 1.37f);
            float flicker = 0.90f + (0.10f * MathF.Sin((animTime * 11.2f) + phase)) + (0.05f * MathF.Cos((animTime * 17.9f) + phase));
            float sway = MathF.Sin((animTime * 7.1f) + phase) * 1.5f * scale;
            Vector2 flamePos = center + new Vector2(0f, flameOffsetY * tileScale);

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
                batch.FillCircle(flamePos + new Vector2(ex, ey), (1.2f - (et * 0.5f)) * scale, s_emberColor with { A = ea }, segments: 6);
            }

            lights.Add(new PointLight(flamePos, lightRadius * flicker, lightColor, baseIntensity * flicker));
        }
    }
}
