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
/// Renders arcane glow and orbiting rune-mote vector overlays plus dynamic <see cref="PointLight"/> illumination
/// for visible <see cref="StructureKind.Waystone"/> structures.
/// </summary>
internal static class WaystoneEffectRenderer
{
    private const float WaystoneRadius = 132f;

    private static readonly ColorRgba s_glowInner = new(96, 224, 255, 125);
    private static readonly ColorRgba s_glowOuter = new(139, 92, 246, 0);
    private static readonly ColorRgba s_moteCyan = new(103, 232, 249, 220);
    private static readonly ColorRgba s_moteViolet = new(192, 132, 252, 210);
    private static readonly ColorRgba s_lightColor = new(142, 210, 255, 255);

    /// <summary>Draws visible waystone arcane rune-motes and appends their point lights.</summary>
    public static void DrawVisibleWaystones(
        GeometryBatch batch,
        ReadOnlySpan<(int Tx, int Ty)> waystones,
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

        if (waystones.IsEmpty)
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

        for (int i = 0; i < waystones.Length; i++)
        {
            (int tx, int ty) = waystones[i];
            bool inGeom = tx >= minTx && tx <= maxTx && ty >= minTy && ty <= maxTy;
            bool inLight = collectLights && tx >= lightMinTx && tx <= lightMaxTx && ty >= lightMinTy && ty <= lightMaxTy;
            if (!inGeom && !inLight)
            {
                continue;
            }

            Vector2 center = new((tx + 0.5f) * tileSize, (ty + 0.5f) * tileSize);
            float phase = (tx * 0.91f) + (ty * 1.43f);
            float pulse = 0.92f + (0.08f * MathF.Sin((animTime * 2.8f) + phase));
            Vector2 runeCenter = center + new Vector2(0f, -8f * tileScale);

            if (inGeom)
            {
                batch.FillRadialGradient(runeCenter, 22f * tileScale * pulse, s_glowInner, s_glowOuter, segments: 16);

                for (int m = 0; m < 4; m++)
                {
                    float mt = ((animTime * 0.55f) + (m * 0.25f) + (phase * 0.15f)) % 1.0f;
                    float angle = (mt * MathF.Tau) + (m * 1.57f) + phase;
                    float mx = MathF.Cos(angle) * (6.5f + (mt * 3.5f)) * tileScale;
                    float my = (-2f - (mt * 16f) + (MathF.Sin(angle) * 2.2f)) * tileScale;
                    ColorRgba baseColor = (m & 1) == 0 ? s_moteCyan : s_moteViolet;
                    byte alpha = (byte)(baseColor.A * MathF.Sin(mt * MathF.PI));
                    float r = 1.6f * tileScale;
                    batch.FillRectangle(new RectangleF(runeCenter.X + mx - r, runeCenter.Y + my - r, r * 2f, r * 2f), baseColor with { A = alpha });
                }
            }

            if (inLight)
            {
                lights.Add(new PointLight(runeCenter, WaystoneRadius * pulse, s_lightColor, 0.80f * pulse));
            }
        }
    }
}
