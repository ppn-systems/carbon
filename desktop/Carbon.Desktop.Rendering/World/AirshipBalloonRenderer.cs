// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Collections.Generic;
using System.Numerics;
using Carbon.Desktop.Rendering.Atmospherics;
using Carbon.Desktop.Rendering.World.Structures;
using Carbon.Graphics.Batching.Common;
using Carbon.Graphics.Batching.Geometry;
using Carbon.Maps.Building;
using Carbon.Maps.Streaming;

namespace Carbon.Desktop.Rendering.World;

/// <summary>
/// Renders anchored <see cref="Carbon.Maps.Building.Structures.StructureKind.AirshipBalloon"/> landmarks dynamically on the top foreground layer
/// and provides the shared ornate airship artwork for the sky-transfer flight animation (ADR-050).
/// </summary>
internal static class AirshipBalloonRenderer
{
    private static readonly ColorRgba s_shadowInner = new(10, 14, 24, 145);
    private static readonly ColorRgba s_shadowOuter = new(10, 14, 24, 0);
    private static readonly ColorRgba s_ropeColor = new(214, 200, 175, 230);
    private static readonly ColorRgba s_ropeNetColor = new(168, 134, 92, 175);
    private static readonly ColorRgba s_basketDark = new(82, 42, 16, 255);
    private static readonly ColorRgba s_basketWood = new(156, 92, 42, 255);
    private static readonly ColorRgba s_basketWeave = new(126, 70, 30, 255);
    private static readonly ColorRgba s_basketRim = new(224, 164, 82, 255);
    private static readonly ColorRgba s_sandbag = new(180, 156, 118, 255);
    private static readonly ColorRgba s_canopyDeep = new(122, 18, 30, 255);
    private static readonly ColorRgba s_canopyRed = new(196, 34, 46, 255);
    private static readonly ColorRgba s_canopyCrimson = new(226, 58, 58, 255);
    private static readonly ColorRgba s_canopyCream = new(252, 238, 198, 255);
    private static readonly ColorRgba s_canopyCreamShade = new(228, 208, 164, 255);
    private static readonly ColorRgba s_canopyGold = new(245, 185, 52, 255);
    private static readonly ColorRgba s_gemCyan = new(56, 189, 248, 255);
    private static readonly ColorRgba s_canopyHighlight = new(255, 252, 240, 125);
    private static readonly ColorRgba s_crownCap = new(108, 16, 26, 255);
    private static readonly ColorRgba s_flameOuter = new(249, 115, 22, 235);
    private static readonly ColorRgba s_flameCore = new(254, 240, 138, 255);
    private static readonly ColorRgba s_pennantColor = new(250, 204, 21, 250);
    private static readonly ColorRgba s_bannerCrimson = new(185, 28, 44, 245);
    private static readonly ColorRgba s_burnerLightColor = new(255, 176, 86, 255);

    internal static void DrawVisibleBalloons(
        GeometryBatch batch,
        ChunkWorld2D chunkWorld,
        List<PointLight> lights,
        float tileSize,
        float minX,
        float maxX,
        float minY,
        float maxY,
        float animTime,
        float nightFactor = 0f,
        float rainIntensity = 0f)
    {
        ArgumentNullException.ThrowIfNull(batch);
        ArgumentNullException.ThrowIfNull(chunkWorld);
        ArgumentNullException.ThrowIfNull(lights);

        int minTx = (int)MathF.Floor(minX / tileSize) - 2;
        int maxTx = (int)MathF.Ceiling(maxX / tileSize) + 2;
        int minTy = (int)MathF.Floor(minY / tileSize) - 2;
        int maxTy = (int)MathF.Ceiling(maxY / tileSize) + 5;

        BuildingGrid buildings = chunkWorld.Buildings;
        if (buildings.StructureCount == 0)
        {
            return;
        }

        IReadOnlyList<(int Tx, int Ty)> balloons = VisibleStructureEffectIndex.GetSnapshot(buildings).AirshipBalloons;
        for (int i = 0; i < balloons.Count; i++)
        {
            (int tx, int ty) = balloons[i];
            if (tx < minTx || tx > maxTx || ty < minTy || ty > maxTy)
            {
                continue;
            }

            Vector2 anchor = new((tx + 0.5f) * tileSize, (ty + 0.5f) * tileSize);
            DrawAirship(batch, lights, anchor, animTime, scale: 1.0f, drawMooring: true, nightFactor, rainIntensity);
        }
    }

    /// <summary>
    /// Draws the ornate 2.5D royal airship balloon centered at <paramref name="anchor"/>.
    /// Shared between the docked world landmark and the sky-flight transfer transition.
    /// </summary>
    internal static void DrawAirship(
        GeometryBatch batch,
        List<PointLight>? lights,
        Vector2 anchor,
        float animTime,
        float scale,
        bool drawMooring,
        float nightFactor = 0f,
        float rainIntensity = 0f)
    {
        ArgumentNullException.ThrowIfNull(batch);

        float night = Math.Clamp(nightFactor, 0f, 1f);
        float rain = Math.Clamp(rainIntensity, 0f, 1f);
        float windStrength = WindField.Strength(animTime, rain);
        float gust = drawMooring ? WindField.Gust(animTime, anchor) : 0.5f + (0.5f * MathF.Sin(animTime * 1.1f));

        float phase = drawMooring ? (anchor.X * 0.03f) + (anchor.Y * 0.02f) : 0.7f;
        float bobAmp = (4.6f + (rain * 2.2f)) * scale;
        float bobY = MathF.Sin((animTime * (2.05f + (rain * 0.75f))) + phase) * bobAmp;

        // Downwind lean (+X) plus gusty oscillation when weather picks up.
        float swayX = ((windStrength * (1.4f + (2.8f * gust))) + (MathF.Cos((animTime * (1.15f + (rain * 0.85f))) + phase) * (2.2f + (rain * 3.0f)))) * scale;
        float flamePulse = 0.86f + (0.16f * MathF.Sin((animTime * 16f) + phase));

        Vector2 gondolaCenter = anchor + new Vector2(swayX * 0.55f, (-16f * scale) + (bobY * 0.65f));
        Vector2 canopyCenter = anchor + new Vector2(swayX, (-76f * scale) + bobY);
        Vector2 ringCenter = canopyCenter + new Vector2(0f, 36f * scale);

        if (drawMooring)
        {
            DrawMooring(batch, anchor, gondolaCenter, bobY, scale);
        }

        DrawGondola(batch, lights, gondolaCenter, flamePulse, night, scale);
        DrawSuspensionStruts(batch, gondolaCenter, ringCenter, scale);
        DrawBurnerAndLight(batch, lights, gondolaCenter, animTime, phase, flamePulse, night, scale);
        DrawEnvelope(batch, canopyCenter, ringCenter, scale);
        DrawCrownPennant(batch, canopyCenter, animTime, phase, rain, windStrength, scale);
    }

    private static Vector2 Pt(Vector2 origin, float dx, float dy, float scale) =>
        origin + (new Vector2(dx, dy) * scale);

    private static void DrawMooring(GeometryBatch batch, Vector2 anchor, Vector2 gondolaCenter, float bobY, float scale)
    {
        float shadowRadius = (30f * scale) - (bobY * 0.45f);
        batch.FillRadialGradient(Pt(anchor, 2f, 9f, scale), shadowRadius, s_shadowInner, s_shadowOuter, segments: 24, scaleY: 0.55f);

        DrawMooringRopeAndStake(batch, Pt(anchor, -20f, -5f, scale), Pt(gondolaCenter, -14f, 3f, scale), scale);
        DrawMooringRopeAndStake(batch, Pt(anchor, 20f, -5f, scale), Pt(gondolaCenter, 14f, 3f, scale), scale);
        DrawMooringRopeAndStake(batch, Pt(anchor, -20f, 11f, scale), Pt(gondolaCenter, -14f, 6f, scale), scale);
        DrawMooringRopeAndStake(batch, Pt(anchor, 20f, 11f, scale), Pt(gondolaCenter, 14f, 6f, scale), scale);
    }

    private static void DrawMooringRopeAndStake(GeometryBatch batch, Vector2 stakePos, Vector2 gondolaAttach, float scale)
    {
        batch.FillCircle(stakePos, 2.1f * scale, s_basketDark, segments: 8);
        batch.FillCircle(stakePos, 1.1f * scale, s_basketRim, segments: 6);
        batch.DrawLine(stakePos, gondolaAttach, s_ropeColor, 1.35f * scale);
    }

    private static void DrawGondola(GeometryBatch batch, List<PointLight>? lights, Vector2 gondolaCenter, float flamePulse, float night, float scale)
    {
        float gw = 30f * scale;
        float gh = 14f * scale;
        batch.FillRectangle(new RectangleF(gondolaCenter.X - (gw * 0.5f), gondolaCenter.Y - (4f * scale), gw, gh), s_basketDark);
        batch.FillRectangle(new RectangleF(gondolaCenter.X - (gw * 0.5f) + scale, gondolaCenter.Y - (3f * scale), gw - (2f * scale), gh - (3f * scale)), s_basketWood);
        batch.FillRectangle(new RectangleF(gondolaCenter.X - (gw * 0.5f) + scale, gondolaCenter.Y + scale, gw - (2f * scale), 1.6f * scale), s_basketWeave);
        batch.FillRectangle(new RectangleF(gondolaCenter.X - (gw * 0.5f) + scale, gondolaCenter.Y + (5f * scale), gw - (2f * scale), 1.6f * scale), s_basketWeave);
        batch.FillRectangle(new RectangleF(gondolaCenter.X - (gw * 0.5f) - scale, gondolaCenter.Y - (6.5f * scale), gw + (2f * scale), 3.2f * scale), s_basketRim);

        batch.FillCircle(Pt(gondolaCenter, -15.5f, 4.5f, scale), 2.8f * scale, s_sandbag, segments: 10);
        batch.FillCircle(Pt(gondolaCenter, 15.5f, 4.5f, scale), 2.8f * scale, s_sandbag, segments: 10);

        Span<Vector2> frontDrape =
        [
            Pt(gondolaCenter, -5f, -3.5f, scale),
            Pt(gondolaCenter, 5f, -3.5f, scale),
            Pt(gondolaCenter, 4f, 7f, scale),
            Pt(gondolaCenter, 0f, 10f, scale),
            Pt(gondolaCenter, -4f, 7f, scale),
        ];
        batch.FillConvexPolygon(frontDrape, s_bannerCrimson);
        batch.FillCircle(Pt(gondolaCenter, 0f, 2f, scale), 2.1f * scale, s_canopyGold, segments: 10);

        DrawLantern(batch, lights, Pt(gondolaCenter, -14f, -8f, scale), flamePulse, night, scale);
        DrawLantern(batch, lights, Pt(gondolaCenter, 14f, -8f, scale), flamePulse, night, scale);
    }

    private static void DrawLantern(GeometryBatch batch, List<PointLight>? lights, Vector2 pos, float flamePulse, float night, float scale)
    {
        float glow = 0.45f + (0.85f * night);
        batch.FillRadialGradient(pos, (5.5f + (4.5f * night)) * scale * flamePulse, s_flameOuter, s_shadowOuter, segments: 10);
        batch.FillCircle(pos, (1.8f + (0.7f * night)) * scale, s_flameCore, segments: 8);
        if (lights is not null && night > 0.1f)
        {
            lights.Add(new PointLight(pos, (68f + (42f * night)) * scale, s_burnerLightColor, 0.35f * glow * flamePulse));
        }
    }

    private static void DrawSuspensionStruts(GeometryBatch batch, Vector2 gondolaCenter, Vector2 ringCenter, float scale)
    {
        batch.DrawLine(Pt(gondolaCenter, -13f, -6f, scale), Pt(ringCenter, -15f, 0f, scale), s_ropeColor, 1.5f * scale);
        batch.DrawLine(Pt(gondolaCenter, 13f, -6f, scale), Pt(ringCenter, 15f, 0f, scale), s_ropeColor, 1.5f * scale);
        batch.DrawLine(Pt(gondolaCenter, -5f, -6f, scale), Pt(ringCenter, -6f, 1f, scale), s_ropeColor, 1.25f * scale);
        batch.DrawLine(Pt(gondolaCenter, 5f, -6f, scale), Pt(ringCenter, 6f, 1f, scale), s_ropeColor, 1.25f * scale);
    }

    private static void DrawBurnerAndLight(
        GeometryBatch batch,
        List<PointLight>? lights,
        Vector2 gondolaCenter,
        float animTime,
        float phase,
        float flamePulse,
        float night,
        float scale)
    {
        Vector2 flamePos = Pt(gondolaCenter, 0f, -16f, scale);
        batch.FillRadialGradient(flamePos, (10.5f + (4.5f * night)) * scale * flamePulse, s_flameOuter, s_shadowOuter, segments: 14);
        batch.FillCircle(flamePos, (4.2f + (0.8f * night)) * scale * flamePulse, s_flameCore, segments: 12);
        for (int e = 0; e < 3; e++)
        {
            float et = ((animTime * 1.9f) + (e * 0.33f) + phase) % 1.0f;
            float ex = MathF.Sin((et * 8f) + e) * 3.5f * scale;
            float ey = -et * 14f * scale;
            batch.FillCircle(flamePos + new Vector2(ex, ey), (1.8f - (et * 1.1f)) * scale, s_flameCore, segments: 6);
        }

        lights?.Add(new PointLight(flamePos, (130f + (60f * night)) * scale, s_burnerLightColor, (0.55f + (0.55f * night)) * flamePulse));
    }

    private static void DrawEnvelope(GeometryBatch batch, Vector2 canopyCenter, Vector2 ringCenter, float scale)
    {
        Span<Vector2> skirt =
        [
            Pt(canopyCenter, -34f, 4f, scale),
            Pt(canopyCenter, 34f, 4f, scale),
            Pt(ringCenter, 15f, 0f, scale),
            Pt(ringCenter, -15f, 0f, scale),
        ];
        batch.FillConvexPolygon(skirt, s_canopyDeep);

        batch.FillCircle(Pt(canopyCenter, 2.5f, 2.5f, scale), 36f * scale, s_canopyDeep, segments: 32);
        batch.FillCircle(canopyCenter, 35f * scale, s_canopyRed, segments: 32);
        batch.FillCircle(Pt(canopyCenter, -4.5f, -3.5f, scale), 30f * scale, s_canopyCrimson, segments: 28);

        Span<Vector2> leftGore =
        [
            Pt(canopyCenter, -14f, -32f, scale),
            Pt(canopyCenter, -8f, -33f, scale),
            Pt(canopyCenter, -18f, 3f, scale),
            Pt(canopyCenter, -12f, 32f, scale),
            Pt(canopyCenter, -19f, 29f, scale),
            Pt(canopyCenter, -26f, 2f, scale),
        ];
        batch.FillConvexPolygon(leftGore, s_canopyCream);

        Span<Vector2> rightGore =
        [
            Pt(canopyCenter, 8f, -33f, scale),
            Pt(canopyCenter, 14f, -32f, scale),
            Pt(canopyCenter, 26f, 2f, scale),
            Pt(canopyCenter, 19f, 29f, scale),
            Pt(canopyCenter, 12f, 32f, scale),
            Pt(canopyCenter, 18f, 3f, scale),
        ];
        batch.FillConvexPolygon(rightGore, s_canopyCreamShade);

        Span<Vector2> centerGore =
        [
            Pt(canopyCenter, -5.5f, -35f, scale),
            Pt(canopyCenter, 5.5f, -35f, scale),
            Pt(canopyCenter, 12f, 3f, scale),
            Pt(canopyCenter, 6.5f, 35f, scale),
            Pt(canopyCenter, -6.5f, 35f, scale),
            Pt(canopyCenter, -12f, 3f, scale),
        ];
        batch.FillConvexPolygon(centerGore, s_canopyCream);

        batch.DrawLine(Pt(canopyCenter, -12f, 3f, scale), Pt(ringCenter, -7f, 0f, scale), s_ropeNetColor, 1.2f * scale);
        batch.DrawLine(Pt(canopyCenter, 12f, 3f, scale), Pt(ringCenter, 7f, 0f, scale), s_ropeNetColor, 1.2f * scale);
        batch.DrawLine(Pt(canopyCenter, -24f, 3f, scale), Pt(ringCenter, -13f, 0f, scale), s_ropeNetColor, 1.1f * scale);
        batch.DrawLine(Pt(canopyCenter, 24f, 3f, scale), Pt(ringCenter, 13f, 0f, scale), s_ropeNetColor, 1.1f * scale);

        batch.FillRadialGradient(Pt(canopyCenter, -13f, -15f, scale), 18f * scale, s_canopyHighlight, s_shadowOuter, segments: 18);

        batch.FillRectangle(new RectangleF(ringCenter.X - (16f * scale), ringCenter.Y - (2.2f * scale), 32f * scale, 4.4f * scale), s_canopyGold);
        batch.FillRectangle(new RectangleF(canopyCenter.X - (31f * scale), canopyCenter.Y + scale, 62f * scale, 3.2f * scale), s_canopyGold);
        batch.FillCircle(Pt(canopyCenter, 0f, 2.5f, scale), 4.0f * scale, s_gemCyan, segments: 12);
        batch.FillCircle(Pt(canopyCenter, -16f, 2.5f, scale), 2.8f * scale, s_gemCyan, segments: 10);
        batch.FillCircle(Pt(canopyCenter, 16f, 2.5f, scale), 2.8f * scale, s_gemCyan, segments: 10);
    }

    private static void DrawCrownPennant(GeometryBatch batch, Vector2 canopyCenter, float animTime, float phase, float rain, float windStrength, float scale)
    {
        batch.FillCircle(Pt(canopyCenter, 0f, -34f, scale), 7.5f * scale, s_crownCap, segments: 16);
        batch.FillCircle(Pt(canopyCenter, 0f, -35f, scale), 3.0f * scale, s_canopyGold, segments: 12);

        float flutter = MathF.Sin((animTime * (6.8f + (rain * 9.0f))) + phase) * (3.2f + (windStrength * 2.2f)) * scale;
        float tailExtend = (15f + (windStrength * 3.5f)) * scale;
        Vector2 mastBase = Pt(canopyCenter, 0f, -38f, scale);
        Vector2 mastTop = mastBase + new Vector2(0f, -14f * scale);
        batch.DrawLine(mastBase, mastTop, s_basketRim, 1.6f * scale);
        batch.FillTriangle(
            mastTop,
            mastTop + new Vector2(tailExtend, (3f * scale) + flutter),
            mastTop + new Vector2(0f, 7f * scale),
            s_pennantColor);
    }
}
