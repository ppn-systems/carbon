// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Collections.Generic;
using System.Numerics;
using Carbon.Desktop.Rendering.Atmospherics;
using Carbon.Desktop.Rendering.World.Structures;
using Carbon.Graphics.Batching.Common;
using Carbon.Graphics.Batching.Geometry;
using Carbon.Maps.Building;
using Carbon.Maps.Building.Structures;
using Carbon.Maps.Streaming;

namespace Carbon.Desktop.Rendering.World;

/// <summary>
/// Renders flickering flame, ember, steam, and arcane rune-mote vector overlays plus dynamic
/// <see cref="PointLight"/> illumination for visible <see cref="StructureKind.StandingTorch"/>,
/// <see cref="StructureKind.WallTorch"/>, <see cref="StructureKind.CookingPot"/>, and
/// <see cref="StructureKind.Waystone"/> structures.
/// </summary>
internal static class TorchAndWaystoneRenderer
{
    private const float StandingTorchRadius = 176f;
    private const float WallTorchRadius = 164f;
    private const float CookingPotRadius = 118f;
    private const float WaystoneRadius = 132f;

    private static readonly ColorRgba s_torchGlowInner = new(255, 168, 62, 130);
    private static readonly ColorRgba s_torchGlowOuter = new(255, 120, 24, 0);
    private static readonly ColorRgba s_torchFlameOuter = new(249, 115, 22, 235);
    private static readonly ColorRgba s_torchFlameCore = new(254, 243, 199, 250);
    private static readonly ColorRgba s_emberColor = new(253, 224, 71, 225);
    private static readonly ColorRgba s_standingTorchLight = new(255, 182, 92, 255);
    private static readonly ColorRgba s_wallTorchLight = new(255, 176, 86, 255);

    private static readonly ColorRgba s_cookingGlowInner = new(255, 148, 56, 110);
    private static readonly ColorRgba s_cookingGlowOuter = new(234, 88, 12, 0);
    private static readonly ColorRgba s_cookingSteamColor = new(226, 232, 240, 72);
    private static readonly ColorRgba s_cookingLight = new(255, 162, 74, 255);

    private static readonly ColorRgba s_waystoneGlowInner = new(96, 224, 255, 125);
    private static readonly ColorRgba s_waystoneGlowOuter = new(139, 92, 246, 0);
    private static readonly ColorRgba s_waystoneMoteCyan = new(103, 232, 249, 220);
    private static readonly ColorRgba s_waystoneMoteViolet = new(192, 132, 252, 210);
    private static readonly ColorRgba s_waystoneLight = new(142, 210, 255, 255);

    /// <summary>
    /// Draws animated vector overlays and appends <see cref="PointLight"/> entries for every visible
    /// torch, cooking pot, and waystone within the camera bounds.
    /// </summary>
    public static void DrawVisibleEffects(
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

        VisibleStructureEffectIndex snapshot = VisibleStructureEffectIndex.GetSnapshot(buildings);

        IReadOnlyList<(int Tx, int Ty)> standingTorches = snapshot.StandingTorches;
        for (int i = 0; i < standingTorches.Count; i++)
        {
            (int tx, int ty) = standingTorches[i];
            if (IsVisible(tx, ty, minTx, maxTx, minTy, maxTy))
            {
                Vector2 center = new((tx + 0.5f) * tileSize, (ty + 0.5f) * tileSize);
                DrawTorch(batch, lights, center, tx, ty, animTime, flameOffsetY: -10f, scale: 1f, StandingTorchRadius, s_standingTorchLight, 0.88f);
            }
        }

        IReadOnlyList<(int Tx, int Ty)> wallTorches = snapshot.WallTorches;
        for (int i = 0; i < wallTorches.Count; i++)
        {
            (int tx, int ty) = wallTorches[i];
            if (IsVisible(tx, ty, minTx, maxTx, minTy, maxTy))
            {
                Vector2 center = new((tx + 0.5f) * tileSize, (ty + 0.5f) * tileSize);
                DrawTorch(batch, lights, center, tx, ty, animTime, flameOffsetY: -8f, scale: 0.85f, WallTorchRadius, s_wallTorchLight, 0.84f);
            }
        }

        IReadOnlyList<(int Tx, int Ty)> cookingPots = snapshot.CookingPots;
        for (int i = 0; i < cookingPots.Count; i++)
        {
            (int tx, int ty) = cookingPots[i];
            if (IsVisible(tx, ty, minTx, maxTx, minTy, maxTy))
            {
                Vector2 center = new((tx + 0.5f) * tileSize, (ty + 0.5f) * tileSize);
                DrawCookingPot(batch, lights, center, tx, ty, animTime);
            }
        }

        IReadOnlyList<(int Tx, int Ty)> waystones = snapshot.Waystones;
        for (int i = 0; i < waystones.Count; i++)
        {
            (int tx, int ty) = waystones[i];
            if (IsVisible(tx, ty, minTx, maxTx, minTy, maxTy))
            {
                Vector2 center = new((tx + 0.5f) * tileSize, (ty + 0.5f) * tileSize);
                DrawWaystone(batch, lights, center, tx, ty, animTime);
            }
        }
    }

    private static bool IsVisible(int tx, int ty, int minTx, int maxTx, int minTy, int maxTy) =>
        tx >= minTx && tx <= maxTx && ty >= minTy && ty <= maxTy;

    private static void DrawTorch(
        GeometryBatch batch,
        List<PointLight> lights,
        Vector2 center,
        int tx,
        int ty,
        float animTime,
        float flameOffsetY,
        float scale,
        float lightRadius,
        ColorRgba lightColor,
        float baseIntensity)
    {
        float phase = (tx * 0.83f) + (ty * 1.37f);
        float flicker = 0.90f + (0.10f * MathF.Sin((animTime * 11.2f) + phase)) + (0.05f * MathF.Cos((animTime * 17.9f) + phase));
        float sway = MathF.Sin((animTime * 7.1f) + phase) * 1.5f * scale;
        Vector2 flamePos = center + new Vector2(0f, flameOffsetY);

        batch.FillRadialGradient(flamePos, 15f * scale * flicker, s_torchGlowInner, s_torchGlowOuter, segments: 14);
        batch.FillCircle(flamePos, 3.6f * scale * flicker, s_torchFlameOuter, segments: 10);
        batch.FillTriangle(
            flamePos + new Vector2(-3.2f * scale * flicker, 0f),
            flamePos + new Vector2(3.2f * scale * flicker, 0f),
            flamePos + new Vector2(sway, -9.5f * scale * flicker),
            s_torchFlameOuter);
        batch.FillCircle(flamePos + new Vector2(sway * 0.25f, -1.6f * scale), 1.8f * scale * flicker, s_torchFlameCore, segments: 8);

        for (int e = 0; e < 2; e++)
        {
            float et = ((animTime * 1.55f) + (e * 0.5f) + phase) % 1.0f;
            float ex = MathF.Sin((et * 8.5f) + e + phase) * 3.0f * scale;
            float ey = -3f - (et * 14f * scale);
            byte ea = (byte)(s_emberColor.A * (1f - et));
            batch.FillCircle(flamePos + new Vector2(ex, ey), (1.2f - (et * 0.5f)) * scale, s_emberColor with { A = ea }, segments: 6);
        }

        lights.Add(new PointLight(flamePos, lightRadius * flicker, lightColor, baseIntensity * flicker));
    }

    private static void DrawCookingPot(
        GeometryBatch batch,
        List<PointLight> lights,
        Vector2 center,
        int tx,
        int ty,
        float animTime)
    {
        float phase = (tx * 0.67f) + (ty * 1.13f);
        float flicker = 0.91f + (0.09f * MathF.Sin((animTime * 9.4f) + phase)) + (0.04f * MathF.Cos((animTime * 15.1f) + phase));
        Vector2 hearthPos = center + new Vector2(0f, 3f);

        batch.FillRadialGradient(hearthPos, 18f * flicker, s_cookingGlowInner, s_cookingGlowOuter, segments: 14);

        for (int s = 0; s < 2; s++)
        {
            float st = ((animTime * 0.65f) + (s * 0.5f) + (phase * 0.1f)) % 1.0f;
            float sx = MathF.Sin((st * 5.2f) + s + phase) * 3.2f;
            float sy = -7f - (st * 16f);
            byte sa = (byte)(s_cookingSteamColor.A * (1f - st));
            batch.FillCircle(center + new Vector2(sx, sy), 2.2f + (st * 2.6f), s_cookingSteamColor with { A = sa }, segments: 8);
        }

        lights.Add(new PointLight(hearthPos, CookingPotRadius * flicker, s_cookingLight, 0.72f * flicker));
    }

    private static void DrawWaystone(
        GeometryBatch batch,
        List<PointLight> lights,
        Vector2 center,
        int tx,
        int ty,
        float animTime)
    {
        float phase = (tx * 0.91f) + (ty * 1.43f);
        float pulse = 0.92f + (0.08f * MathF.Sin((animTime * 2.8f) + phase));
        Vector2 runeCenter = center + new Vector2(0f, -8f);

        batch.FillRadialGradient(runeCenter, 22f * pulse, s_waystoneGlowInner, s_waystoneGlowOuter, segments: 16);

        for (int m = 0; m < 4; m++)
        {
            float mt = ((animTime * 0.55f) + (m * 0.25f) + (phase * 0.15f)) % 1.0f;
            float angle = (mt * MathF.Tau) + (m * 1.57f) + phase;
            float mx = MathF.Cos(angle) * (6.5f + (mt * 3.5f));
            float my = -2f - (mt * 16f) + (MathF.Sin(angle) * 2.2f);
            ColorRgba baseColor = (m & 1) == 0 ? s_waystoneMoteCyan : s_waystoneMoteViolet;
            byte alpha = (byte)(baseColor.A * MathF.Sin(mt * MathF.PI));
            batch.FillCircle(runeCenter + new Vector2(mx, my), 1.6f, baseColor with { A = alpha }, segments: 6);
        }

        lights.Add(new PointLight(runeCenter, WaystoneRadius * pulse, s_waystoneLight, 0.80f * pulse));
    }
}
