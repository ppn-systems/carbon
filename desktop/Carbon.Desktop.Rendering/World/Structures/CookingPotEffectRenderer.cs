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
        ReadOnlySpan<(int Tx, int Ty)> cookingPots,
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

        if (cookingPots.IsEmpty)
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

        for (int i = 0; i < cookingPots.Length; i++)
        {
            (int tx, int ty) = cookingPots[i];
            bool inGeom = tx >= minTx && tx <= maxTx && ty >= minTy && ty <= maxTy;
            bool inLight = collectLights && tx >= lightMinTx && tx <= lightMaxTx && ty >= lightMinTy && ty <= lightMaxTy;
            if (!inGeom && !inLight)
            {
                continue;
            }

            Vector2 center = new((tx + 0.5f) * tileSize, (ty + 0.5f) * tileSize);
            float phase = (tx * 0.67f) + (ty * 1.13f);
            float flicker = 0.91f + (0.09f * MathF.Sin((animTime * 9.4f) + phase)) + (0.04f * MathF.Cos((animTime * 15.1f) + phase));
            Vector2 hearthPos = center + new Vector2(0f, 3f * tileScale);

            if (inGeom)
            {
                batch.FillRadialGradient(hearthPos, 18f * tileScale * flicker, s_glowInner, s_glowOuter, segments: 14);

                for (int s = 0; s < 2; s++)
                {
                    float st = ((animTime * 0.65f) + (s * 0.5f) + (phase * 0.1f)) % 1.0f;
                    float sx = MathF.Sin((st * 5.2f) + s + phase) * 3.2f * tileScale;
                    float sy = (-7f - (st * 16f)) * tileScale;
                    byte sa = (byte)(s_steamColor.A * (1f - st));
                    batch.FillCircle(center + new Vector2(sx, sy), (2.2f + (st * 2.6f)) * tileScale, s_steamColor with { A = sa }, segments: 8);
                }
            }

            if (inLight)
            {
                lights.Add(new PointLight(hearthPos, CookingPotRadius * flicker, s_lightColor, 0.72f * flicker));
            }
        }
    }
}
