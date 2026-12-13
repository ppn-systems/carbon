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

        IReadOnlyList<(int Tx, int Ty)> waystones = VisibleStructureEffectIndex.GetSnapshot(buildings).Waystones;
        for (int i = 0; i < waystones.Count; i++)
        {
            (int tx, int ty) = waystones[i];
            if (tx < minTx || tx > maxTx || ty < minTy || ty > maxTy)
            {
                continue;
            }

            Vector2 center = new((tx + 0.5f) * tileSize, (ty + 0.5f) * tileSize);
            float phase = (tx * 0.91f) + (ty * 1.43f);
            float pulse = 0.92f + (0.08f * MathF.Sin((animTime * 2.8f) + phase));
            Vector2 runeCenter = center + new Vector2(0f, -8f * tileScale);

            batch.FillRadialGradient(runeCenter, 22f * tileScale * pulse, s_glowInner, s_glowOuter, segments: 16);

            for (int m = 0; m < 4; m++)
            {
                float mt = ((animTime * 0.55f) + (m * 0.25f) + (phase * 0.15f)) % 1.0f;
                float angle = (mt * MathF.Tau) + (m * 1.57f) + phase;
                float mx = MathF.Cos(angle) * (6.5f + (mt * 3.5f)) * tileScale;
                float my = (-2f - (mt * 16f) + (MathF.Sin(angle) * 2.2f)) * tileScale;
                ColorRgba baseColor = (m & 1) == 0 ? s_moteCyan : s_moteViolet;
                byte alpha = (byte)(baseColor.A * MathF.Sin(mt * MathF.PI));
                batch.FillCircle(runeCenter + new Vector2(mx, my), 1.6f * tileScale, baseColor with { A = alpha }, segments: 6);
            }

            lights.Add(new PointLight(runeCenter, WaystoneRadius * pulse, s_lightColor, 0.80f * pulse));
        }
    }
}
