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
/// Renders warm hearth glow and rising steam vector overlays plus dynamic <see cref="PointLight"/> illumination
/// for visible <see cref="StructureKind.CookingPot"/> structures.
/// </summary>
internal static class CookingPotEffectRenderer
{
    private const float CookingPotRadius = 118f;

    private static readonly ColorRgba s_glowInner = new(255, 148, 56, 110);
    private static readonly ColorRgba s_glowOuter = new(234, 88, 12, 0);
    private static readonly ColorRgba s_steamColor = new(226, 232, 240, 72);
    private static readonly ColorRgba s_lightColor = new(255, 162, 74, 255);

    /// <summary>Draws visible cooking pot hearth glow and steam wisps and appends their point lights.</summary>
    public static void DrawVisibleCookingPots(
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

        IReadOnlyList<(int Tx, int Ty)> cookingPots = VisibleStructureEffectIndex.GetSnapshot(buildings).CookingPots;
        for (int i = 0; i < cookingPots.Count; i++)
        {
            (int tx, int ty) = cookingPots[i];
            if (tx < minTx || tx > maxTx || ty < minTy || ty > maxTy)
            {
                continue;
            }

            Vector2 center = new((tx + 0.5f) * tileSize, (ty + 0.5f) * tileSize);
            float phase = (tx * 0.67f) + (ty * 1.13f);
            float flicker = 0.91f + (0.09f * MathF.Sin((animTime * 9.4f) + phase)) + (0.04f * MathF.Cos((animTime * 15.1f) + phase));
            Vector2 hearthPos = center + new Vector2(0f, 3f * tileScale);

            batch.FillRadialGradient(hearthPos, 18f * tileScale * flicker, s_glowInner, s_glowOuter, segments: 14);

            for (int s = 0; s < 2; s++)
            {
                float st = ((animTime * 0.65f) + (s * 0.5f) + (phase * 0.1f)) % 1.0f;
                float sx = MathF.Sin((st * 5.2f) + s + phase) * 3.2f * tileScale;
                float sy = (-7f - (st * 16f)) * tileScale;
                byte sa = (byte)(s_steamColor.A * (1f - st));
                batch.FillCircle(center + new Vector2(sx, sy), (2.2f + (st * 2.6f)) * tileScale, s_steamColor with { A = sa }, segments: 8);
            }

            lights.Add(new PointLight(hearthPos, CookingPotRadius * flicker, s_lightColor, 0.72f * flicker));
        }
    }
}
