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

namespace Carbon.Desktop.Rendering.World;

/// <summary>
/// Renders anchored <see cref="StructureType.AirshipBalloon"/> landmarks dynamically on the top foreground layer
/// and provides the shared ornate airship artwork for the sky-transfer flight animation (ADR-050).
/// </summary>
public static class AirshipBalloonRenderer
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
        float animTime)
    {
        int minTx = (int)MathF.Floor(minX / tileSize) - 2;
        int maxTx = (int)MathF.Ceiling(maxX / tileSize) + 2;
        int minTy = (int)MathF.Floor(minY / tileSize) - 2;
        int maxTy = (int)MathF.Ceiling(maxY / tileSize) + 5;

        BuildingGrid buildings = chunkWorld.Buildings;
        for (int ty = minTy; ty <= maxTy; ty++)
        {
            for (int tx = minTx; tx <= maxTx; tx++)
            {
                if (!buildings.TryGetStructure(tx, ty, out StructureTile st) || st.IsDestroyed || st.Type != StructureType.AirshipBalloon)
                {
                    continue;
                }

                Vector2 anchor = new((tx + 0.5f) * tileSize, (ty + 0.5f) * tileSize);
                DrawAirship(batch, lights, anchor, animTime, scale: 1.0f, drawMooring: true);
            }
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
        bool drawMooring)
    {
        float phase = drawMooring ? (anchor.X * 0.03f) + (anchor.Y * 0.02f) : 0.7f;
        float bobY = MathF.Sin((animTime * 2.1f) + phase) * 5.0f * scale;
        float swayX = MathF.Cos((animTime * 1.15f) + phase) * 2.5f * scale;
        float flamePulse = 0.86f + (0.16f * MathF.Sin((animTime * 16f) + phase));

        // 1. Soft ground shadow on the launch deck.
        if (drawMooring)
        {
            float shadowRadius = (30f * scale) - (bobY * 0.45f);
            batch.FillRadialGradient(anchor + (new Vector2(2f, 9f) * scale), shadowRadius, s_shadowInner, s_shadowOuter, segments: 24, scaleY: 0.55f);
        }

        // 2. Mooring anchor posts + taut ropes connecting deck to the floating gondola.
        Vector2 gondolaCenter = anchor + new Vector2(swayX * 0.55f, (-16f * scale) + (bobY * 0.65f));
        if (drawMooring)
        {
            Vector2 postNW = anchor + (new Vector2(-20f, -5f) * scale);
            Vector2 postNE = anchor + (new Vector2(20f, -5f) * scale);
            Vector2 postSW = anchor + (new Vector2(-20f, 11f) * scale);
            Vector2 postSE = anchor + (new Vector2(20f, 11f) * scale);
            batch.DrawLine(postNW, gondolaCenter + (new Vector2(-14f, 3f) * scale), s_ropeColor, 1.35f * scale);
            batch.DrawLine(postNE, gondolaCenter + (new Vector2(14f, 3f) * scale), s_ropeColor, 1.35f * scale);
            batch.DrawLine(postSW, gondolaCenter + (new Vector2(-14f, 6f) * scale), s_ropeColor, 1.35f * scale);
            batch.DrawLine(postSE, gondolaCenter + (new Vector2(14f, 6f) * scale), s_ropeColor, 1.35f * scale);
        }

        // 3. 3D Woven Gondola Basket + Brass Railings + Sandbags + Royal Banner + Side Lanterns.
        float gw = 30f * scale;
        float gh = 14f * scale;
        batch.FillRectangle(new RectangleF(gondolaCenter.X - (gw * 0.5f), gondolaCenter.Y - (4f * scale), gw, gh), s_basketDark);
        batch.FillRectangle(new RectangleF(gondolaCenter.X - (gw * 0.5f) + scale, gondolaCenter.Y - (3f * scale), gw - (2f * scale), gh - (3f * scale)), s_basketWood);
        // Horizontal weave ribs
        batch.FillRectangle(new RectangleF(gondolaCenter.X - (gw * 0.5f) + scale, gondolaCenter.Y + scale, gw - (2f * scale), 1.6f * scale), s_basketWeave);
        batch.FillRectangle(new RectangleF(gondolaCenter.X - (gw * 0.5f) + scale, gondolaCenter.Y + (5f * scale), gw - (2f * scale), 1.6f * scale), s_basketWeave);
        // Brass upper rim & corner posts
        batch.FillRectangle(new RectangleF(gondolaCenter.X - (gw * 0.5f) - scale, gondolaCenter.Y - (6.5f * scale), gw + (2f * scale), 3.2f * scale), s_basketRim);
        // Hanging ballast sandbags
        batch.FillCircle(gondolaCenter + (new Vector2(-15.5f, 4.5f) * scale), 2.8f * scale, s_sandbag, segments: 10);
        batch.FillCircle(gondolaCenter + (new Vector2(15.5f, 4.5f) * scale), 2.8f * scale, s_sandbag, segments: 10);
        // Royal crimson & gold front crest pennant on gondola
        Span<Vector2> frontDrape =
        [
            gondolaCenter + (new Vector2(-5f, -3.5f) * scale),
            gondolaCenter + (new Vector2(5f, -3.5f) * scale),
            gondolaCenter + (new Vector2(4f, 7f) * scale),
            gondolaCenter + (new Vector2(0f, 10f) * scale),
            gondolaCenter + (new Vector2(-4f, 7f) * scale),
        ];
        batch.FillConvexPolygon(frontDrape, s_bannerCrimson);
        batch.FillCircle(gondolaCenter + (new Vector2(0f, 2f) * scale), 2.1f * scale, s_canopyGold, segments: 10);

        // Side warm lanterns on gondola posts
        Vector2 leftLantern = gondolaCenter + (new Vector2(-14f, -8f) * scale);
        Vector2 rightLantern = gondolaCenter + (new Vector2(14f, -8f) * scale);
        batch.FillRadialGradient(leftLantern, 6.5f * scale * flamePulse, s_flameOuter, s_shadowOuter, segments: 10);
        batch.FillCircle(leftLantern, 2.0f * scale, s_flameCore, segments: 8);
        batch.FillRadialGradient(rightLantern, 6.5f * scale * flamePulse, s_flameOuter, s_shadowOuter, segments: 10);
        batch.FillCircle(rightLantern, 2.0f * scale, s_flameCore, segments: 8);

        // 4. Brass Suspension Struts & Ropes rising from gondola to canopy burner ring.
        Vector2 canopyCenter = anchor + new Vector2(swayX, (-76f * scale) + bobY);
        Vector2 ringCenter = canopyCenter + new Vector2(0f, 36f * scale);
        batch.DrawLine(gondolaCenter + (new Vector2(-13f, -6f) * scale), ringCenter + (new Vector2(-15f, 0f) * scale), s_ropeColor, 1.5f * scale);
        batch.DrawLine(gondolaCenter + (new Vector2(13f, -6f) * scale), ringCenter + (new Vector2(15f, 0f) * scale), s_ropeColor, 1.5f * scale);
        batch.DrawLine(gondolaCenter + (new Vector2(-5f, -6f) * scale), ringCenter + (new Vector2(-6f, 1f) * scale), s_ropeColor, 1.25f * scale);
        batch.DrawLine(gondolaCenter + (new Vector2(5f, -6f) * scale), ringCenter + (new Vector2(6f, 1f) * scale), s_ropeColor, 1.25f * scale);

        // 5. Animated Twin-Jet Burner Flame + Rising Embers + Warm Point Light.
        Vector2 flamePos = gondolaCenter + (new Vector2(0f, -16f) * scale);
        batch.FillRadialGradient(flamePos, 11f * scale * flamePulse, s_flameOuter, s_shadowOuter, segments: 14);
        batch.FillCircle(flamePos, 4.4f * scale * flamePulse, s_flameCore, segments: 12);
        for (int e = 0; e < 3; e++)
        {
            float et = ((animTime * 1.9f) + (e * 0.33f) + phase) % 1.0f;
            float ex = MathF.Sin((et * 8f) + e) * 3.5f * scale;
            float ey = -et * 14f * scale;
            batch.FillCircle(flamePos + new Vector2(ex, ey), (1.8f - (et * 1.1f)) * scale, s_flameCore, segments: 6);
        }

        lights?.Add(new PointLight(flamePos, 145f * scale, s_burnerLightColor, 0.65f * flamePulse));

        // 6. Grand Teardrop Royal Hot-Air Balloon Envelope.
        // Tapered lower skirt cone from belly down to burner ring.
        Span<Vector2> skirt =
        [
            canopyCenter + (new Vector2(-34f, 4f) * scale),
            canopyCenter + (new Vector2(34f, 4f) * scale),
            ringCenter + (new Vector2(15f, 0f) * scale),
            ringCenter + (new Vector2(-15f, 0f) * scale),
        ];
        batch.FillConvexPolygon(skirt, s_canopyDeep);

        // Upper rounded dome + shaded right rim + sunlit crimson core.
        batch.FillCircle(canopyCenter + (new Vector2(2.5f, 2.5f) * scale), 36f * scale, s_canopyDeep, segments: 32);
        batch.FillCircle(canopyCenter, 35f * scale, s_canopyRed, segments: 32);
        batch.FillCircle(canopyCenter + (new Vector2(-4.5f, -3.5f) * scale), 30f * scale, s_canopyCrimson, segments: 28);

        // Side cream/gold gores (left sunlit, right shaded).
        Span<Vector2> leftGore =
        [
            canopyCenter + (new Vector2(-14f, -32f) * scale),
            canopyCenter + (new Vector2(-8f, -33f) * scale),
            canopyCenter + (new Vector2(-18f, 3f) * scale),
            canopyCenter + (new Vector2(-12f, 32f) * scale),
            canopyCenter + (new Vector2(-19f, 29f) * scale),
            canopyCenter + (new Vector2(-26f, 2f) * scale),
        ];
        batch.FillConvexPolygon(leftGore, s_canopyCream);

        Span<Vector2> rightGore =
        [
            canopyCenter + (new Vector2(8f, -33f) * scale),
            canopyCenter + (new Vector2(14f, -32f) * scale),
            canopyCenter + (new Vector2(26f, 2f) * scale),
            canopyCenter + (new Vector2(19f, 29f) * scale),
            canopyCenter + (new Vector2(12f, 32f) * scale),
            canopyCenter + (new Vector2(18f, 3f) * scale),
        ];
        batch.FillConvexPolygon(rightGore, s_canopyCreamShade);

        // Central royal cream gore.
        Span<Vector2> centerGore =
        [
            canopyCenter + (new Vector2(-5.5f, -35f) * scale),
            canopyCenter + (new Vector2(5.5f, -35f) * scale),
            canopyCenter + (new Vector2(12f, 3f) * scale),
            canopyCenter + (new Vector2(6.5f, 35f) * scale),
            canopyCenter + (new Vector2(-6.5f, 35f) * scale),
            canopyCenter + (new Vector2(-12f, 3f) * scale),
        ];
        batch.FillConvexPolygon(centerGore, s_canopyCream);

        // Rope harness lattice hugging the envelope contour.
        batch.DrawLine(canopyCenter + (new Vector2(-12f, 3f) * scale), ringCenter + (new Vector2(-7f, 0f) * scale), s_ropeNetColor, 1.2f * scale);
        batch.DrawLine(canopyCenter + (new Vector2(12f, 3f) * scale), ringCenter + (new Vector2(7f, 0f) * scale), s_ropeNetColor, 1.2f * scale);
        batch.DrawLine(canopyCenter + (new Vector2(-24f, 3f) * scale), ringCenter + (new Vector2(-13f, 0f) * scale), s_ropeNetColor, 1.1f * scale);
        batch.DrawLine(canopyCenter + (new Vector2(24f, 3f) * scale), ringCenter + (new Vector2(13f, 0f) * scale), s_ropeNetColor, 1.1f * scale);

        // Sunlit top-left specular sheen for 3D curvature.
        batch.FillRadialGradient(canopyCenter + (new Vector2(-13f, -15f) * scale), 18f * scale, s_canopyHighlight, s_shadowOuter, segments: 18);

        // Royal gold collar, equatorial crest band, and sapphire sky-gem medallions.
        batch.FillRectangle(new RectangleF(ringCenter.X - (16f * scale), ringCenter.Y - (2.2f * scale), 32f * scale, 4.4f * scale), s_canopyGold);
        batch.FillRectangle(new RectangleF(canopyCenter.X - (31f * scale), canopyCenter.Y + (1f * scale), 62f * scale, 3.2f * scale), s_canopyGold);
        batch.FillCircle(canopyCenter + (new Vector2(0f, 2.5f) * scale), 4.0f * scale, s_gemCyan, segments: 12);
        batch.FillCircle(canopyCenter + (new Vector2(-16f, 2.5f) * scale), 2.8f * scale, s_gemCyan, segments: 10);
        batch.FillCircle(canopyCenter + (new Vector2(16f, 2.5f) * scale), 2.8f * scale, s_gemCyan, segments: 10);

        // Crown finial cap & fluttering royal pennant flag at the apex.
        batch.FillCircle(canopyCenter + (new Vector2(0f, -34f) * scale), 7.5f * scale, s_crownCap, segments: 16);
        batch.FillCircle(canopyCenter + (new Vector2(0f, -35f) * scale), 3.0f * scale, s_canopyGold, segments: 12);

        float flutter = MathF.Sin((animTime * 6.8f) + phase) * 4.2f * scale;
        Vector2 mastBase = canopyCenter + (new Vector2(0f, -38f) * scale);
        Vector2 mastTop = mastBase + (new Vector2(0f, -14f) * scale);
        batch.DrawLine(mastBase, mastTop, s_basketRim, 1.6f * scale);
        batch.FillTriangle(
            mastTop,
            mastTop + new Vector2(16f * scale, (3f * scale) + flutter),
            mastTop + new Vector2(0f, 7f * scale),
            s_pennantColor);
    }
}
