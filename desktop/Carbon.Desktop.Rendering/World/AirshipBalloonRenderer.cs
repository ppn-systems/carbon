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
/// with 2.5D volumetric shading, bobbing flight animation, swaying mooring ropes, burner flame glow, and ground shadow
/// so wooden launch decks or cliff edges never clip over the balloon (ADR-050).
/// </summary>
internal static class AirshipBalloonRenderer
{
    private static readonly ColorRgba s_shadowInner = new(10, 14, 24, 128);
    private static readonly ColorRgba s_shadowOuter = new(10, 14, 24, 0);
    private static readonly ColorRgba s_ropeColor = new(214, 200, 175, 225);
    private static readonly ColorRgba s_basketDark = new(102, 54, 20, 255);
    private static readonly ColorRgba s_basketWood = new(156, 92, 42, 255);
    private static readonly ColorRgba s_basketRim = new(196, 134, 68, 255);
    private static readonly ColorRgba s_canopyDeep = new(148, 24, 34, 255);
    private static readonly ColorRgba s_canopyRed = new(212, 42, 48, 255);
    private static readonly ColorRgba s_canopyCream = new(252, 238, 198, 255);
    private static readonly ColorRgba s_canopyGold = new(245, 185, 52, 255);
    private static readonly ColorRgba s_canopyHighlight = new(255, 252, 240, 120);
    private static readonly ColorRgba s_crownCap = new(118, 20, 28, 255);
    private static readonly ColorRgba s_flameOuter = new(249, 115, 22, 235);
    private static readonly ColorRgba s_flameCore = new(254, 240, 138, 255);
    private static readonly ColorRgba s_pennantColor = new(250, 204, 21, 245);
    private static readonly ColorRgba s_burnerLightColor = new(255, 176, 86, 255);

    public static void DrawVisibleBalloons(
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
        int maxTy = (int)MathF.Ceiling(maxY / tileSize) + 4;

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
                DrawBalloon(batch, lights, anchor, animTime);
            }
        }
    }

    private static void DrawBalloon(GeometryBatch batch, List<PointLight> lights, Vector2 anchor, float animTime)
    {
        float phase = (anchor.X * 0.03f) + (anchor.Y * 0.02f);
        float bobY = MathF.Sin((animTime * 2.1f) + phase) * 4.5f;
        float swayX = MathF.Cos((animTime * 1.15f) + phase) * 2.5f;
        float flamePulse = 0.85f + (0.15f * MathF.Sin((animTime * 15f) + phase));

        // 1. Soft ground shadow on the launch deck.
        float shadowRadius = 24f - (bobY * 0.45f);
        batch.FillRadialGradient(anchor + new Vector2(2f, 8f), shadowRadius, s_shadowInner, s_shadowOuter, segments: 24, scaleY: 0.55f);

        // 2. Mooring anchor posts + ropes connecting deck to the floating gondola.
        Vector2 gondolaCenter = anchor + new Vector2(swayX * 0.55f, -14f + (bobY * 0.65f));
        Vector2 postNW = anchor + new Vector2(-18f, -4f);
        Vector2 postNE = anchor + new Vector2(18f, -4f);
        Vector2 postSW = anchor + new Vector2(-18f, 10f);
        Vector2 postSE = anchor + new Vector2(18f, 10f);
        batch.DrawLine(postNW, gondolaCenter + new Vector2(-11f, 3f), s_ropeColor, 1.3f);
        batch.DrawLine(postNE, gondolaCenter + new Vector2(11f, 3f), s_ropeColor, 1.3f);
        batch.DrawLine(postSW, gondolaCenter + new Vector2(-11f, 6f), s_ropeColor, 1.3f);
        batch.DrawLine(postSE, gondolaCenter + new Vector2(11f, 6f), s_ropeColor, 1.3f);

        // 3. 3D Woven Gondola Basket.
        batch.FillRectangle(new RectangleF(gondolaCenter.X - 12f, gondolaCenter.Y - 4f, 24f, 12f), s_basketDark);
        batch.FillRectangle(new RectangleF(gondolaCenter.X - 11f, gondolaCenter.Y - 3f, 22f, 9f), s_basketWood);
        batch.FillRectangle(new RectangleF(gondolaCenter.X - 13f, gondolaCenter.Y - 6f, 26f, 3f), s_basketRim);

        // 4. Ropes rising from gondola to canopy ring.
        Vector2 canopyCenter = anchor + new Vector2(swayX, -58f + bobY);
        Vector2 ringCenter = canopyCenter + new Vector2(0f, 24f);
        batch.DrawLine(gondolaCenter + new Vector2(-11f, -5f), ringCenter + new Vector2(-13f, 0f), s_ropeColor, 1.4f);
        batch.DrawLine(gondolaCenter + new Vector2(11f, -5f), ringCenter + new Vector2(13f, 0f), s_ropeColor, 1.4f);
        batch.DrawLine(gondolaCenter + new Vector2(-4f, -5f), ringCenter + new Vector2(-5f, 1f), s_ropeColor, 1.2f);
        batch.DrawLine(gondolaCenter + new Vector2(4f, -5f), ringCenter + new Vector2(5f, 1f), s_ropeColor, 1.2f);

        // 5. Animated Burner Flame + Warm Point Light.
        Vector2 flamePos = gondolaCenter + new Vector2(0f, -13f);
        batch.FillRadialGradient(flamePos, 7f * flamePulse, s_flameOuter, s_shadowOuter, segments: 14);
        batch.FillCircle(flamePos, 3.2f * flamePulse, s_flameCore, segments: 12);
        lights.Add(new PointLight(flamePos, 110f, s_burnerLightColor, 0.55f * flamePulse));

        // 6. Volumetric 3D Balloon Envelope (teardrop silhouette + shaded gores + highlight + royal gold band).
        Span<Vector2> skirt =
        [
            canopyCenter + new Vector2(-28f, 4f),
            canopyCenter + new Vector2(28f, 4f),
            ringCenter + new Vector2(13f, 0f),
            ringCenter + new Vector2(-13f, 0f),
        ];
        batch.FillConvexPolygon(skirt, s_canopyDeep);

        batch.FillCircle(canopyCenter + new Vector2(2f, 2f), 31f, s_canopyDeep, segments: 32);
        batch.FillCircle(canopyCenter, 30f, s_canopyRed, segments: 32);
        batch.FillRadialGradient(canopyCenter + new Vector2(-8f, -4f), 26f, s_canopyCream, new ColorRgba(240, 210, 150, 0), segments: 20);

        Span<Vector2> centerGore =
        [
            canopyCenter + new Vector2(-5f, -29f),
            canopyCenter + new Vector2(5f, -29f),
            canopyCenter + new Vector2(11f, 2f),
            canopyCenter + new Vector2(6f, 24f),
            canopyCenter + new Vector2(-6f, 24f),
            canopyCenter + new Vector2(-11f, 2f),
        ];
        batch.FillConvexPolygon(centerGore, s_canopyCream);

        batch.FillRadialGradient(canopyCenter + new Vector2(-10f, -12f), 14f, s_canopyHighlight, s_shadowOuter, segments: 18);

        batch.FillRectangle(new RectangleF(ringCenter.X - 14f, ringCenter.Y - 2f, 28f, 4f), s_canopyGold);
        batch.FillCircle(canopyCenter + new Vector2(0f, -29f), 6.5f, s_crownCap, segments: 16);

        float flutter = MathF.Sin((animTime * 6.5f) + phase) * 3.5f;
        Vector2 mastBase = canopyCenter + new Vector2(0f, -33f);
        Vector2 mastTop = mastBase + new Vector2(0f, -12f);
        batch.DrawLine(mastBase, mastTop, s_basketRim, 1.5f);
        batch.FillTriangle(
            mastTop,
            mastTop + new Vector2(13f, 3f + flutter),
            mastTop + new Vector2(0f, 6f),
            s_pennantColor);
    }
}
