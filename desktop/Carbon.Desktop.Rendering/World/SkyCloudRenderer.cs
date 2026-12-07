// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Collections.Generic;
using System.Numerics;
using Carbon.Desktop.Rendering.Atmospherics;
using Carbon.Graphics.Batching.Common;
using Carbon.Graphics.Batching.Geometry;
using Carbon.Maps.Biomes;
using Carbon.Maps.Building;
using Carbon.Maps.Building.Structures;
using Carbon.Maps.Data;
using Carbon.Maps.Props;
using Carbon.Maps.Streaming;

namespace Carbon.Desktop.Rendering.World;

/// <summary>
/// Renders floating-sky atmosphere and island underside geometry for <see cref="BiomeType.SkyAbyss"/> zones such as
/// Skyhaven (ADR-050): day/dusk/night sky washes &amp; twinkling stars, multi-layer parallax drifting clouds, jagged
/// underside rock spires with trailing vines &amp; bobbing shards, rainbow sky waterfalls, overhead sakura petals, and
/// glowing crystal motes. Steady-state rendering allocates zero heap memory.
/// </summary>
internal static class SkyCloudRenderer
{
    private static readonly ColorRgba s_deepCloudDay = new(165, 206, 250, 72);
    private static readonly ColorRgba s_cloudShadowDay = new(148, 195, 245, 96);
    private static readonly ColorRgba s_cloudBodyDay = new(244, 248, 255, 195);
    private static readonly ColorRgba s_cloudHighlightDay = new(255, 255, 255, 230);

    private static readonly ColorRgba s_deepCloudWarm = new(242, 168, 152, 76);
    private static readonly ColorRgba s_cloudShadowWarm = new(218, 146, 158, 98);
    private static readonly ColorRgba s_cloudBodyWarm = new(255, 224, 202, 200);
    private static readonly ColorRgba s_cloudHighlightWarm = new(255, 245, 220, 232);

    private static readonly ColorRgba s_deepCloudNight = new(44, 64, 118, 72);
    private static readonly ColorRgba s_cloudShadowNight = new(56, 80, 142, 92);
    private static readonly ColorRgba s_cloudBodyNight = new(132, 158, 212, 170);
    private static readonly ColorRgba s_cloudHighlightNight = new(186, 206, 245, 200);

    private static readonly ColorRgba s_mistWisp = new(255, 255, 255, 52);
    private static readonly ColorRgba s_dawnHorizonGlow = new(255, 176, 128, 56);
    private static readonly ColorRgba s_nightVoidWash = new(16, 26, 58, 92);
    private static readonly ColorRgba s_starBright = new(240, 248, 255, 215);
    private static readonly ColorRgba s_starSoft = new(190, 220, 255, 145);
    private static readonly ColorRgba s_birdWing = new(71, 96, 138, 145);

    private static readonly ColorRgba s_spireDark = new(48, 58, 78, 250);
    private static readonly ColorRgba s_spireMid = new(82, 96, 122, 250);
    private static readonly ColorRgba s_spireFacet = new(118, 134, 162, 245);
    private static readonly ColorRgba s_spireFade = new(52, 66, 92, 90);
    private static readonly ColorRgba s_spireCrystal = new(125, 211, 252, 210);
    private static readonly ColorRgba s_shardShadow = new(36, 46, 66, 230);
    private static readonly ColorRgba s_shardRock = new(148, 163, 184, 245);
    private static readonly ColorRgba s_shardLit = new(226, 232, 240, 245);
    private static readonly ColorRgba s_vineColor = new(34, 139, 76, 215);
    private static readonly ColorRgba s_vineBlossom = new(244, 114, 182, 230);

    private static readonly ColorRgba s_waterfallUpper = new(112, 208, 248, 232);
    private static readonly ColorRgba s_waterfallMid = new(76, 180, 238, 180);
    private static readonly ColorRgba s_waterfallLower = new(186, 230, 253, 86);
    private static readonly ColorRgba s_waterfallFoam = new(245, 251, 255, 240);
    private static readonly ColorRgba s_rainbowOuter = new(251, 146, 160, 48);
    private static readonly ColorRgba s_rainbowMid = new(253, 224, 112, 46);
    private static readonly ColorRgba s_rainbowInner = new(103, 232, 249, 44);

    private static readonly ColorRgba s_sakuraPetal = new(249, 168, 212, 215);
    private static readonly ColorRgba s_sakuraBright = new(253, 232, 245, 225);
    private static readonly ColorRgba s_sunMote = new(254, 240, 178, 118);
    private static readonly ColorRgba s_fireflyCore = new(253, 230, 138, 235);
    private static readonly ColorRgba s_fireflyGlow = new(250, 204, 21, 76);
    private static readonly ColorRgba s_crystalMote = new(125, 211, 252, 215);
    private static readonly ColorRgba s_shrineMote = new(196, 181, 253, 215);
    private static readonly ColorRgba s_crystalLightColor = new(110, 215, 255, 255);
    private static readonly ColorRgba s_pillarLanternColor = new(255, 198, 118, 255);
    private static readonly ColorRgba s_transparent = new(0, 0, 0, 0);

    public static void DrawDriftingClouds(
        GeometryBatch batch,
        ChunkWorld2D chunkWorld,
        float tileSize,
        float minX,
        float maxX,
        float minY,
        float maxY,
        float animTime) =>
        DrawSkyAtmosphere(batch, chunkWorld, tileSize, minX, maxX, minY, maxY, Vector2.Zero, animTime, hour: 12f, nightFactor: 0f, rainIntensity: 0f);

    /// <summary>
    /// Draws Pass 2 sky atmosphere: time-of-day sky washes, stars, parallax cloud banks, distant sky birds,
    /// hanging floating island underside spires &amp; vines, bobbing crystal shards, and cascading sky waterfalls.
    /// </summary>
    public static void DrawSkyAtmosphere(
        GeometryBatch batch,
        ChunkWorld2D chunkWorld,
        float tileSize,
        float minX,
        float maxX,
        float minY,
        float maxY,
        Vector2 cameraPos,
        float animTime,
        float hour,
        float nightFactor,
        float rainIntensity)
    {
        ArgumentNullException.ThrowIfNull(batch);
        ArgumentNullException.ThrowIfNull(chunkWorld);

        float warmFactor = ComputeHorizonWarmth(hour);
        ResolveCloudPalette(nightFactor, warmFactor, out ColorRgba deepCloud, out ColorRgba cloudShadow, out ColorRgba cloudBody, out ColorRgba cloudHighlight);

        DrawSkyTimeWashAndStars(batch, chunkWorld, tileSize, minX, maxX, minY, maxY, cameraPos, animTime, nightFactor, warmFactor);
        DrawCloudGrid(batch, chunkWorld, tileSize, minX, maxX, minY, maxY, cameraPos, animTime, parallax: 0.82f, speedX: 4.0f, speedY: 1.2f, cellSize: 320, seedSalt: 0x3A19F2C1u, distant: true, deepCloud, cloudShadow, cloudBody, cloudHighlight);
        DrawDistantSkyBirds(batch, chunkWorld, tileSize, minX, maxX, minY, maxY, cameraPos, animTime, nightFactor, rainIntensity);
        DrawCloudGrid(batch, chunkWorld, tileSize, minX, maxX, minY, maxY, cameraPos, animTime, parallax: 0.64f, speedX: 9.5f, speedY: 2.6f, cellSize: 232, seedSalt: 0x517CC1B7u, distant: false, deepCloud, cloudShadow, cloudBody, cloudHighlight);

        DrawFloatingIslandUnderside(batch, chunkWorld, tileSize, minX, maxX, minY, maxY, animTime);
        DrawFloatingRockShards(batch, chunkWorld, tileSize, minX, maxX, minY, maxY, animTime);
        DrawSkyWaterfalls(batch, chunkWorld, tileSize, minX, maxX, minY, maxY, animTime, cloudBody, cloudHighlight, nightFactor, rainIntensity);
        DrawCloudGrid(batch, chunkWorld, tileSize, minX, maxX, minY, maxY, cameraPos, animTime, parallax: 0.40f, speedX: 14.5f, speedY: 3.4f, cellSize: 280, seedSalt: 0x7A2B9C11u, distant: true, s_mistWisp, cloudShadow, cloudBody, cloudHighlight);
    }

    /// <summary>
    /// Draws Pass 4 foreground sky life OVER canopies and roofs: fluttering sakura petals, golden sun-motes,
    /// nighttime fireflies, rising crystal/shrine sparks, and warm/arcane night lights.
    /// </summary>
    public static void DrawSkyForegroundAtmosphere(
        GeometryBatch batch,
        ChunkWorld2D chunkWorld,
        List<PointLight> lights,
        float tileSize,
        float minX,
        float maxX,
        float minY,
        float maxY,
        float animTime,
        float nightFactor,
        float rainIntensity)
    {
        ArgumentNullException.ThrowIfNull(batch);
        ArgumentNullException.ThrowIfNull(chunkWorld);
        ArgumentNullException.ThrowIfNull(lights);

        DrawSakuraPetals(batch, chunkWorld, tileSize, minX, maxX, minY, maxY, animTime, rainIntensity);
        DrawGardenMotesAndFireflies(batch, chunkWorld, lights, tileSize, minX, maxX, minY, maxY, animTime, nightFactor, rainIntensity);
        DrawCrystalAndShrineAtmosphere(batch, chunkWorld, lights, minX, maxX, minY, maxY, animTime, nightFactor);
        DrawSkyBridgeAndHarborLanterns(batch, chunkWorld, lights, tileSize, minX, maxX, minY, maxY, animTime, nightFactor);
    }

    /// <summary>Draws a soft volumetric cloud cluster centered at <paramref name="center"/>.</summary>
    internal static void DrawCloudPuff(
        GeometryBatch batch,
        Vector2 center,
        float scale,
        ColorRgba shadow,
        ColorRgba body,
        ColorRgba highlight)
    {
        ColorRgba shadowOuter = shadow.WithAlpha(0);
        ColorRgba bodyOuter = body.WithAlpha(0);
        ColorRgba highlightOuter = highlight.WithAlpha(0);

        batch.FillRadialGradient(center + (new Vector2(4f, 8f) * scale), 38f * scale, shadow, shadowOuter, segments: 18, scaleY: 0.58f);
        batch.FillRadialGradient(center + (new Vector2(-24f, 9f) * scale), 28f * scale, shadow, shadowOuter, segments: 14, scaleY: 0.58f);
        batch.FillRadialGradient(center + (new Vector2(28f, 9f) * scale), 26f * scale, shadow, shadowOuter, segments: 14, scaleY: 0.58f);

        batch.FillRadialGradient(center + (new Vector2(-22f, 2f) * scale), 30f * scale, body, bodyOuter, segments: 16, scaleY: 0.66f);
        batch.FillRadialGradient(center + (new Vector2(24f, 3f) * scale), 27f * scale, body, bodyOuter, segments: 16, scaleY: 0.66f);
        batch.FillRadialGradient(center + (new Vector2(0f, -3f) * scale), 36f * scale, body, bodyOuter, segments: 20, scaleY: 0.68f);

        batch.FillRadialGradient(center + (new Vector2(-17f, -2f) * scale), 21f * scale, highlight, highlightOuter, segments: 14, scaleY: 0.64f);
        batch.FillRadialGradient(center + (new Vector2(-1f, -7f) * scale), 26f * scale, highlight, highlightOuter, segments: 16, scaleY: 0.64f);
        batch.FillRadialGradient(center + (new Vector2(18f, -3f) * scale), 18f * scale, highlight, highlightOuter, segments: 14, scaleY: 0.64f);
    }

    /// <summary>Deterministic spatial hash for procedural sky elements.</summary>
    internal static uint HashCell(int cx, int cy, uint seedSalt)
    {
        uint h = ((uint)cx * 73856093u) ^ ((uint)cy * 19349663u) ^ seedSalt;
        h ^= h >> 16;
        h *= 0x85EBCA6Bu;
        h ^= h >> 13;
        return h;
    }

    private static (int Start, int End) GetCellBounds(float min, float max, float offset, int cellSize) =>
        ((int)MathF.Floor((min - offset) / cellSize) - 1, (int)MathF.Ceiling((max - offset) / cellSize) + 1);

    private static float ComputeHorizonWarmth(float hour)
    {
        float dawn = MathF.Max(0f, 1f - (MathF.Abs(hour - 6.3f) / 1.7f));
        float dusk = MathF.Max(0f, 1f - (MathF.Abs(hour - 18.2f) / 1.8f));
        return Math.Clamp(MathF.Max(dawn, dusk), 0f, 1f);
    }

    private static ColorRgba LerpColor(ColorRgba a, ColorRgba b, float t)
    {
        float k = Math.Clamp(t, 0f, 1f);
        return new ColorRgba(
            (byte)(a.R + ((b.R - a.R) * k)),
            (byte)(a.G + ((b.G - a.G) * k)),
            (byte)(a.B + ((b.B - a.B) * k)),
            (byte)(a.A + ((b.A - a.A) * k)));
    }

    private static void ResolveCloudPalette(
        float nightFactor,
        float warmFactor,
        out ColorRgba deep,
        out ColorRgba shadow,
        out ColorRgba body,
        out ColorRgba highlight)
    {
        deep = LerpColor(s_deepCloudDay, s_deepCloudWarm, warmFactor);
        shadow = LerpColor(s_cloudShadowDay, s_cloudShadowWarm, warmFactor);
        body = LerpColor(s_cloudBodyDay, s_cloudBodyWarm, warmFactor);
        highlight = LerpColor(s_cloudHighlightDay, s_cloudHighlightWarm, warmFactor);

        if (nightFactor > 0.01f)
        {
            deep = LerpColor(deep, s_deepCloudNight, nightFactor);
            shadow = LerpColor(shadow, s_cloudShadowNight, nightFactor);
            body = LerpColor(body, s_cloudBodyNight, nightFactor);
            highlight = LerpColor(highlight, s_cloudHighlightNight, nightFactor);
        }
    }

    private static void DrawSkyTimeWashAndStars(
        GeometryBatch batch,
        ChunkWorld2D chunkWorld,
        float tileSize,
        float minX,
        float maxX,
        float minY,
        float maxY,
        Vector2 cameraPos,
        float animTime,
        float nightFactor,
        float warmFactor)
    {
        int minTx = (int)MathF.Floor(minX / tileSize) - 1;
        int maxTx = (int)MathF.Ceiling(maxX / tileSize) + 1;
        int minTy = (int)MathF.Floor(minY / tileSize) - 1;
        int maxTy = (int)MathF.Ceiling(maxY / tileSize) + 1;

        if (warmFactor > 0.04f || nightFactor > 0.04f)
        {
            ColorRgba wash = nightFactor >= warmFactor
                ? s_nightVoidWash.WithAlphaFactor(nightFactor)
                : s_dawnHorizonGlow.WithAlphaFactor(warmFactor);

            for (int ty = minTy; ty <= maxTy; ty++)
            {
                for (int tx = minTx; tx <= maxTx; tx++)
                {
                    if (chunkWorld.Generator.SampleTile(tx, ty).Biome == BiomeType.SkyAbyss)
                    {
                        batch.FillRectangle(new RectangleF(tx * tileSize, ty * tileSize, tileSize, tileSize), wash);
                    }
                }
            }
        }

        if (nightFactor < 0.22f)
        {
            return;
        }

        const int StarCell = 72;
        Vector2 parallaxShift = cameraPos * 0.90f;
        (int startX, int endX) = GetCellBounds(minX, maxX, parallaxShift.X, StarCell);
        (int startY, int endY) = GetCellBounds(minY, maxY, parallaxShift.Y, StarCell);
        float nightAlpha = Math.Clamp((nightFactor - 0.22f) / 0.5f, 0f, 1f);

        for (int cy = startY; cy <= endY; cy++)
        {
            for (int cx = startX; cx <= endX; cx++)
            {
                uint h = HashCell(cx, cy, 0x6C8E9CF5u);
                if ((h % 10u) >= 4u)
                {
                    continue;
                }

                float wx = (cx * StarCell) + (h & 0x3Fu) + parallaxShift.X;
                float wy = (cy * StarCell) + ((h >> 6) & 0x3Fu) + parallaxShift.Y;
                int tx = (int)MathF.Floor(wx / tileSize);
                int ty = (int)MathF.Floor(wy / tileSize);
                if (chunkWorld.Generator.SampleTile(tx, ty).Biome != BiomeType.SkyAbyss)
                {
                    continue;
                }

                float twinkle = 0.45f + (0.55f * MathF.Sin((animTime * (1.8f + ((h >> 12) & 3u))) + (h & 31u)));
                ColorRgba col = ((h & 1u) == 0u ? s_starBright : s_starSoft).WithAlphaFactor(nightAlpha * twinkle);
                float r = 1.1f + (((h >> 14) & 3u) * 0.45f);
                batch.FillCircle(new Vector2(wx, wy), r, col, segments: 6);
                if ((h & 8u) != 0u && twinkle > 0.72f)
                {
                    batch.DrawLine(new Vector2(wx - (r * 2.4f), wy), new Vector2(wx + (r * 2.4f), wy), col, 0.8f);
                    batch.DrawLine(new Vector2(wx, wy - (r * 2.4f)), new Vector2(wx, wy + (r * 2.4f)), col, 0.8f);
                }
            }
        }
    }

    private static void DrawCloudGrid(
        GeometryBatch batch,
        ChunkWorld2D chunkWorld,
        float tileSize,
        float minX,
        float maxX,
        float minY,
        float maxY,
        Vector2 cameraPos,
        float animTime,
        float parallax,
        float speedX,
        float speedY,
        int cellSize,
        uint seedSalt,
        bool distant,
        ColorRgba deepCloud,
        ColorRgba cloudShadow,
        ColorRgba cloudBody,
        ColorRgba cloudHighlight)
    {
        float driftX = (animTime * speedX) + (cameraPos.X * parallax);
        float driftY = (animTime * speedY) + (cameraPos.Y * parallax);
        (int startCellX, int endCellX) = GetCellBounds(minX, maxX, driftX, cellSize);
        (int startCellY, int endCellY) = GetCellBounds(minY, maxY, driftY, cellSize);

        for (int cy = startCellY; cy <= endCellY; cy++)
        {
            for (int cx = startCellX; cx <= endCellX; cx++)
            {
                uint h = HashCell(cx, cy, seedSalt);
                if ((h % 10u) >= (distant ? 5u : 6u))
                {
                    continue;
                }

                float wx = (cx * cellSize) + ((h & 0x7Fu) * 1.4f) + driftX;
                float wy = (cy * cellSize) + (((h >> 7) & 0x7Fu) * 1.4f) + driftY;
                int tx = (int)MathF.Floor(wx / tileSize);
                int ty = (int)MathF.Floor(wy / tileSize);
                if (chunkWorld.Generator.SampleTile(tx, ty).Biome != BiomeType.SkyAbyss)
                {
                    continue;
                }

                float scale = (distant ? 1.25f : 0.92f) + (((h >> 14) & 0x0Fu) * 0.055f);
                Vector2 center = new(wx, wy);
                if (distant)
                {
                    DrawDistantCloudPuff(batch, center, scale, deepCloud);
                }
                else
                {
                    DrawCloudPuff(batch, center, scale, cloudShadow, cloudBody, cloudHighlight);
                }
            }
        }
    }

    private static void DrawDistantCloudPuff(GeometryBatch batch, Vector2 center, float scale, ColorRgba color)
    {
        ColorRgba outer = color.WithAlpha(0);
        batch.FillRadialGradient(center + (new Vector2(-26f, 2f) * scale), 34f * scale, color, outer, segments: 14, scaleY: 0.56f);
        batch.FillRadialGradient(center + (new Vector2(28f, 4f) * scale), 30f * scale, color, outer, segments: 14, scaleY: 0.56f);
        batch.FillRadialGradient(center, 44f * scale, color, outer, segments: 18, scaleY: 0.58f);
    }

    private static void DrawDistantSkyBirds(
        GeometryBatch batch,
        ChunkWorld2D chunkWorld,
        float tileSize,
        float minX,
        float maxX,
        float minY,
        float maxY,
        Vector2 cameraPos,
        float animTime,
        float nightFactor,
        float rainIntensity)
    {
        float dayVisibility = Math.Clamp(1f - (nightFactor * 1.8f), 0f, 1f) * Math.Clamp(1f - (rainIntensity * 1.2f), 0f, 1f);
        if (dayVisibility < 0.08f)
        {
            return;
        }

        const int BirdCell = 360;
        float driftX = (animTime * 22f) + (cameraPos.X * 0.72f);
        float driftY = (animTime * 5f) + (cameraPos.Y * 0.72f);
        (int startX, int endX) = GetCellBounds(minX, maxX, driftX, BirdCell);
        (int startY, int endY) = GetCellBounds(minY, maxY, driftY, BirdCell);
        ColorRgba wing = s_birdWing.WithAlphaFactor(dayVisibility);

        for (int cy = startY; cy <= endY; cy++)
        {
            for (int cx = startX; cx <= endX; cx++)
            {
                uint h = HashCell(cx, cy, 0x4B1D5EA1u);
                if ((h % 12u) != 0u)
                {
                    continue;
                }

                float bx = (cx * BirdCell) + (h & 0xFFu) + driftX;
                float by = (cy * BirdCell) + ((h >> 8) & 0xFFu) + driftY;
                int tx = (int)MathF.Floor(bx / tileSize);
                int ty = (int)MathF.Floor(by / tileSize);
                if (chunkWorld.Generator.SampleTile(tx, ty).Biome != BiomeType.SkyAbyss)
                {
                    continue;
                }

                for (int b = 0; b < 3; b++)
                {
                    Vector2 p = new(bx - (b * 11f), by + (b * 4f) + (MathF.Sin((animTime * 2.4f) + b) * 2f));
                    float flap = MathF.Sin((animTime * 7.5f) + (b * 1.4f)) * 2.2f;
                    batch.DrawLine(p, p + new Vector2(-4.5f, -1.8f + flap), wing, 1.15f);
                    batch.DrawLine(p, p + new Vector2(4.5f, -1.8f + flap), wing, 1.15f);
                }
            }
        }
    }

    private static void DrawFloatingIslandUnderside(
        GeometryBatch batch,
        ChunkWorld2D chunkWorld,
        float tileSize,
        float minX,
        float maxX,
        float minY,
        float maxY,
        float animTime)
    {
        int minTx = (int)MathF.Floor(minX / tileSize) - 2;
        int maxTx = (int)MathF.Ceiling(maxX / tileSize) + 2;
        int minTy = (int)MathF.Floor(minY / tileSize) - 4;
        int maxTy = (int)MathF.Ceiling(maxY / tileSize) + 2;

        for (int ty = minTy; ty <= maxTy; ty++)
        {
            for (int tx = minTx; tx <= maxTx; tx++)
            {
                MapTile tile = chunkWorld.Generator.SampleTile(tx, ty);
                if (tile.Biome is BiomeType.SkyAbyss or BiomeType.ShallowWater or BiomeType.DeepOcean)
                {
                    continue;
                }

                if (chunkWorld.Generator.SampleTile(tx, ty + 1).Biome != BiomeType.SkyAbyss)
                {
                    continue;
                }

                float x0 = tx * tileSize;
                float y0 = (ty + 1) * tileSize;
                uint h = HashCell(tx, ty, 0x2F41A9C7u);
                float depthTiles = 1.65f + ((h & 0x0Fu) / 15f * 1.15f);
                if (chunkWorld.Generator.SampleTile(tx - 1, ty + 1).Biome != BiomeType.SkyAbyss ||
                    chunkWorld.Generator.SampleTile(tx + 1, ty + 1).Biome != BiomeType.SkyAbyss)
                {
                    depthTiles *= 0.85f;
                }

                float spireH = tileSize * depthTiles;
                float tipX = x0 + (tileSize * (0.28f + (((h >> 4) & 0x0Fu) / 15f * 0.44f)));
                Vector2 topLeft = new(x0, y0 - 1f);
                Vector2 topRight = new(x0 + tileSize, y0 - 1f);
                Vector2 topMid = new(x0 + (tileSize * 0.5f), y0 - 1f);
                Vector2 tip = new(tipX, y0 + spireH);

                // Layered rock belly: sunlit western facet, shaded eastern facet, and mist-faded tail.
                batch.FillTriangle(topLeft, topRight, tip, s_spireMid);
                batch.FillTriangle(topLeft, topMid, tip, s_spireFacet);
                batch.FillTriangle(topMid, topRight, tip, s_spireDark);

                Vector2 midLeft = Vector2.Lerp(topLeft, tip, 0.56f);
                Vector2 midRight = Vector2.Lerp(topRight, tip, 0.56f);
                batch.FillTriangle(midLeft, midRight, tip + new Vector2(0f, tileSize * 0.32f), s_spireFade);

                if (tile.Biome == BiomeType.AlpinePeaks && (h % 4u) == 0u)
                {
                    Vector2 cTop = Vector2.Lerp(topMid, topLeft, 0.35f);
                    Vector2 cBot = Vector2.Lerp(cTop, tip, 0.48f);
                    batch.FillTriangle(cTop + new Vector2(-2.5f, 2f), cTop + new Vector2(2.5f, 2f), cBot, s_spireCrystal);
                }

                if (tile.Biome is BiomeType.LushPlains or BiomeType.BlossomWoods && ((h >> 8) % 3u) == 0u)
                {
                    float sway = MathF.Sin((animTime * 1.9f) + (tx * 0.7f)) * 3.2f;
                    float vineX = x0 + (tileSize * 0.25f) + (((h >> 12) & 7u) * 2.1f);
                    float vineLen = tileSize * (0.55f + (((h >> 16) & 7u) / 7f * 0.6f));
                    Vector2 vStart = new(vineX, y0 - 1f);
                    Vector2 vEnd = new(vineX + sway, y0 + vineLen);
                    batch.DrawLine(vStart, vEnd, s_vineColor, 1.7f);
                    if (tile.Biome == BiomeType.BlossomWoods)
                    {
                        batch.FillCircle(vEnd, 2.2f, s_vineBlossom, segments: 6);
                    }
                }
            }
        }
    }

    private static void DrawFloatingRockShards(
        GeometryBatch batch,
        ChunkWorld2D chunkWorld,
        float tileSize,
        float minX,
        float maxX,
        float minY,
        float maxY,
        float animTime)
    {
        int minTx = (int)MathF.Floor(minX / tileSize) - 1;
        int maxTx = (int)MathF.Ceiling(maxX / tileSize) + 1;
        int minTy = (int)MathF.Floor(minY / tileSize) - 1;
        int maxTy = (int)MathF.Ceiling(maxY / tileSize) + 1;

        for (int ty = minTy; ty <= maxTy; ty++)
        {
            for (int tx = minTx; tx <= maxTx; tx++)
            {
                if (chunkWorld.Generator.SampleTile(tx, ty).Biome != BiomeType.SkyAbyss)
                {
                    continue;
                }

                uint h = HashCell(tx, ty, 0xA41E9B35u);
                if ((h % 19u) != 0u)
                {
                    continue;
                }

                // Only hover shards close to island cliffs (2..3 tiles away).
                bool nearLand =
                    chunkWorld.Generator.SampleTile(tx, ty - 2).Biome != BiomeType.SkyAbyss ||
                    chunkWorld.Generator.SampleTile(tx, ty - 3).Biome != BiomeType.SkyAbyss ||
                    chunkWorld.Generator.SampleTile(tx - 2, ty).Biome != BiomeType.SkyAbyss ||
                    chunkWorld.Generator.SampleTile(tx + 2, ty).Biome != BiomeType.SkyAbyss;
                if (!nearLand)
                {
                    continue;
                }

                float phase = (h & 0x3Fu) * 0.1f;
                float bob = MathF.Sin((animTime * 1.45f) + phase) * 3.6f;
                float sz = 4.5f + (((h >> 6) & 3u) * 1.6f);
                Vector2 c = new(((tx + 0.5f) * tileSize) + (((h >> 8) & 7u) - 3.5f), ((ty + 0.5f) * tileSize) + bob);

                batch.FillRadialGradient(c + new Vector2(0f, sz * 0.4f), sz * 1.7f, s_spireCrystal.WithAlpha(75), s_transparent, segments: 10);
                batch.FillTriangle(
                    c + new Vector2(-sz, -sz * 0.15f),
                    c + new Vector2(sz, -sz * 0.15f),
                    c + new Vector2(0f, sz * 1.35f),
                    s_shardShadow);
                batch.FillTriangle(
                    c + new Vector2(-sz, -sz * 0.15f),
                    c + new Vector2(0f, -sz * 0.85f),
                    c + new Vector2(sz, -sz * 0.15f),
                    s_shardLit);
                batch.FillTriangle(
                    c + new Vector2(-sz * 0.7f, -sz * 0.15f),
                    c + new Vector2(sz * 0.7f, -sz * 0.15f),
                    c + new Vector2(0f, sz * 0.9f),
                    s_shardRock);
            }
        }
    }

    private static void DrawSkyWaterfalls(
        GeometryBatch batch,
        ChunkWorld2D chunkWorld,
        float tileSize,
        float minX,
        float maxX,
        float minY,
        float maxY,
        float animTime,
        ColorRgba cloudBody,
        ColorRgba cloudHighlight,
        float nightFactor,
        float rainIntensity)
    {
        int minTx = (int)MathF.Floor(minX / tileSize) - 1;
        int maxTx = (int)MathF.Ceiling(maxX / tileSize) + 1;
        int minTy = (int)MathF.Floor(minY / tileSize) - 4;
        int maxTy = (int)MathF.Ceiling(maxY / tileSize) + 1;

        for (int ty = minTy; ty <= maxTy; ty++)
        {
            for (int tx = minTx; tx <= maxTx; tx++)
            {
                if (chunkWorld.Generator.SampleTile(tx, ty).Biome != BiomeType.ShallowWater)
                {
                    continue;
                }

                if (chunkWorld.Generator.SampleTile(tx, ty + 1).Biome != BiomeType.SkyAbyss)
                {
                    continue;
                }

                DrawWaterfallCascade(batch, tx, ty, tileSize, animTime, cloudBody, cloudHighlight, nightFactor, rainIntensity);
            }
        }
    }

    private static void DrawWaterfallCascade(
        GeometryBatch batch,
        int tx,
        int ty,
        float tileSize,
        float animTime,
        ColorRgba cloudBody,
        ColorRgba cloudHighlight,
        float nightFactor,
        float rainIntensity)
    {
        float x0 = tx * tileSize;
        float y0 = (ty + 1) * tileSize;
        float dropH = tileSize * 3.4f;
        float upperH = dropH * 0.36f;
        float midH = dropH * 0.36f;
        float lowerH = dropH * 0.28f;

        // Three-band waterfall plume tapering gently as water disperses into cloud mist.
        batch.FillRectangle(new RectangleF(x0 + 1.5f, y0 - 2f, tileSize - 3f, upperH), s_waterfallUpper);
        batch.FillRectangle(new RectangleF(x0 + 3.5f, y0 + upperH - 2f, tileSize - 7f, midH), s_waterfallMid);
        batch.FillRectangle(new RectangleF(x0 + 6f, y0 + upperH + midH - 2f, tileSize - 12f, lowerH), s_waterfallLower);

        float flow = animTime * 48f % 15f;
        for (float sy = flow; sy < dropH - 10f; sy += 15f)
        {
            float fade = Math.Clamp(1f - (sy / dropH), 0.15f, 1f);
            ColorRgba foam = s_waterfallFoam.WithAlphaFactor(fade);
            batch.FillRectangle(new RectangleF(x0 + 5f, y0 + sy, 3.8f, 8f), foam);
            batch.FillRectangle(new RectangleF(x0 + tileSize - 9.5f, y0 + ((sy + 7.5f) % (dropH - 10f)), 3.2f, 7f), foam);
            batch.FillRectangle(new RectangleF(x0 + (tileSize * 0.46f), y0 + ((sy + 4f) % (dropH - 12f)), 2.5f, 6f), foam.WithAlphaFactor(fade * 0.8f));
        }

        // Lip foam and billowing cloud mist at the dispersing base
        batch.FillRectangle(new RectangleF(x0 + 1f, y0 - 2.5f, tileSize - 2f, 4f), s_waterfallFoam);
        float mistPulse = 1f + (0.14f * MathF.Sin((animTime * 3.8f) + tx));
        Vector2 mistCenter = new(x0 + (tileSize * 0.5f), y0 + dropH - 4f);
        ColorRgba mistBody = cloudBody.WithAlpha(205);
        ColorRgba mistHi = cloudHighlight.WithAlpha(215);
        ColorRgba mistOuter = cloudBody.WithAlpha(0);
        batch.FillRadialGradient(mistCenter, 26f * mistPulse, mistBody, mistOuter, segments: 16, scaleY: 0.65f);
        batch.FillRadialGradient(mistCenter + new Vector2(-13f, 2f), 18f * mistPulse, mistHi, mistOuter, segments: 12, scaleY: 0.65f);
        batch.FillRadialGradient(mistCenter + new Vector2(13f, 2f), 18f * mistPulse, mistHi, mistOuter, segments: 12, scaleY: 0.65f);

        if (nightFactor < 0.25f && rainIntensity < 0.30f)
        {
            float shimmer = (1f - (nightFactor * 4f)) * (0.85f + (0.15f * MathF.Sin((animTime * 2f) + tx)));
            Vector2 arcStart = mistCenter + new Vector2(-16f, -10f);
            Vector2 arcEnd = mistCenter + new Vector2(18f, -18f);
            batch.DrawLine(arcStart, arcEnd, s_rainbowOuter.WithAlphaFactor(shimmer), 3.0f);
            batch.DrawLine(arcStart + new Vector2(0f, 2.5f), arcEnd + new Vector2(0f, 2.5f), s_rainbowMid.WithAlphaFactor(shimmer), 2.5f);
            batch.DrawLine(arcStart + new Vector2(0f, 5.0f), arcEnd + new Vector2(0f, 5.0f), s_rainbowInner.WithAlphaFactor(shimmer), 2.5f);
        }
    }

    private static void DrawSakuraPetals(
        GeometryBatch batch,
        ChunkWorld2D chunkWorld,
        float tileSize,
        float minX,
        float maxX,
        float minY,
        float maxY,
        float animTime,
        float rainIntensity)
    {
        const int CellSize = 176;
        (int startX, int endX) = GetCellBounds(minX, maxX, 0f, CellSize);
        (int startY, int endY) = GetCellBounds(minY, maxY, 0f, CellSize);
        float windSpeed = 16f * WindField.Strength(animTime, rainIntensity);

        for (int cy = startY; cy <= endY; cy++)
        {
            for (int cx = startX; cx <= endX; cx++)
            {
                uint h = HashCell(cx, cy, 0x9E3779B9u);
                if ((h & 1u) != 0u)
                {
                    continue;
                }

                float driftX = ((animTime * windSpeed) + (h & 0xFFu)) % CellSize;
                float driftY = ((animTime * 11f) + ((h >> 8) & 0xFFu)) % CellSize;
                float wx = (cx * CellSize) + driftX;
                float wy = (cy * CellSize) + driftY;

                int tx = (int)MathF.Floor(wx / tileSize);
                int ty = (int)MathF.Floor(wy / tileSize);
                BiomeType b = chunkWorld.Generator.SampleTile(tx, ty).Biome;
                if (b is not (BiomeType.BlossomWoods or BiomeType.LushPlains))
                {
                    continue;
                }

                float phase = (animTime * 3.8f) + cx + cy;
                float flutter = MathF.Sin(phase) * 4.5f;
                Vector2 p = new(wx + flutter, wy);
                Vector2 dir = new(MathF.Cos(phase * 0.7f) * 2.8f, MathF.Sin(phase * 0.7f) * 1.9f);
                ColorRgba col = (h & 2u) == 0u ? s_sakuraPetal : s_sakuraBright;
                batch.DrawLine(p - dir, p + dir, col, 2.2f);
            }
        }
    }

    private static void DrawGardenMotesAndFireflies(
        GeometryBatch batch,
        ChunkWorld2D chunkWorld,
        List<PointLight> lights,
        float tileSize,
        float minX,
        float maxX,
        float minY,
        float maxY,
        float animTime,
        float nightFactor,
        float rainIntensity)
    {
        bool isNight = nightFactor > 0.25f;
        if (isNight && rainIntensity > 0.7f)
        {
            return;
        }

        const int CellSize = 160;
        (int startX, int endX) = GetCellBounds(minX, maxX, 0f, CellSize);
        (int startY, int endY) = GetCellBounds(minY, maxY, 0f, CellSize);
        int addedLights = 0;

        for (int cy = startY; cy <= endY; cy++)
        {
            for (int cx = startX; cx <= endX; cx++)
            {
                uint h = HashCell(cx, cy, 0x3C6EF372u);
                if ((h % 3u) != 0u)
                {
                    continue;
                }

                float phase = (h & 0x3Fu) * 0.1f;
                float px = (cx * CellSize) + (h & 0x7Fu) + (MathF.Sin((animTime * 0.85f) + phase) * 14f);
                float py = (cy * CellSize) + ((h >> 7) & 0x7Fu) + (MathF.Cos((animTime * 1.15f) + phase) * 11f);
                int tx = (int)MathF.Floor(px / tileSize);
                int ty = (int)MathF.Floor(py / tileSize);
                BiomeType b = chunkWorld.Generator.SampleTile(tx, ty).Biome;
                if (b is not (BiomeType.BlossomWoods or BiomeType.LushPlains or BiomeType.ShallowWater))
                {
                    continue;
                }

                Vector2 pos = new(px, py);
                if (isNight)
                {
                    float pulse = 0.45f + (0.55f * MathF.Sin((animTime * 3.4f) + phase));
                    float vis = Math.Clamp((nightFactor - 0.25f) / 0.45f, 0f, 1f) * pulse;
                    batch.FillRadialGradient(pos, 8.5f, s_fireflyGlow.WithAlphaFactor(vis), s_transparent, segments: 10);
                    batch.FillCircle(pos, 1.9f, s_fireflyCore.WithAlphaFactor(vis), segments: 8);
                    if (addedLights < 6)
                    {
                        lights.Add(new PointLight(pos, 48f, s_fireflyCore, 0.25f * vis));
                        addedLights++;
                    }
                }
                else
                {
                    float shimmer = 0.5f + (0.5f * MathF.Sin((animTime * 2.1f) + phase));
                    batch.FillCircle(pos, 1.8f, s_sunMote.WithAlphaFactor(shimmer), segments: 6);
                }
            }
        }
    }

    private static void DrawCrystalAndShrineAtmosphere(
        GeometryBatch batch,
        ChunkWorld2D chunkWorld,
        List<PointLight> lights,
        float minX,
        float maxX,
        float minY,
        float maxY,
        float animTime,
        float nightFactor)
    {
        foreach (Chunk2D chunk in chunkWorld.ActiveChunks)
        {
            for (int i = 0; i < chunk.Props.Count; i++)
            {
                MapProp prop = chunk.Props[i];
                if (prop.Destructibility.IsDestroyed)
                {
                    continue;
                }

                if (prop.Type is not (MapPropType.CrystalCluster or MapPropType.GlacialCrystal or MapPropType.AncientShrine))
                {
                    continue;
                }

                float px = prop.WorldPositionX;
                float py = prop.WorldPositionY;
                if (px + 96f < minX || px - 96f > maxX || py + 96f < minY || py - 96f > maxY)
                {
                    continue;
                }

                bool isShrine = prop.Type == MapPropType.AncientShrine;
                ColorRgba moteCol = isShrine ? s_shrineMote : s_crystalMote;
                float baseRadius = isShrine ? 22f : 15f;
                float phase = (px * 0.05f) + (py * 0.03f);

                for (int m = 0; m < 2; m++)
                {
                    float cycle = ((animTime * 0.55f) + (m * 0.5f) + phase) % 1f;
                    float mx = px + (MathF.Sin((cycle * 5.2f) + m + phase) * 8f);
                    float my = py - 8f - (cycle * baseRadius);
                    byte alpha = (byte)(moteCol.A * (1f - cycle));
                    batch.FillCircle(new Vector2(mx, my), isShrine ? 2.1f : 1.7f, moteCol.WithAlpha(alpha), segments: 6);
                }

                if (nightFactor > 0.1f)
                {
                    float pulse = 0.88f + (0.12f * MathF.Sin((animTime * 2.5f) + phase));
                    lights.Add(new PointLight(
                        new Vector2(px, py - 8f),
                        (isShrine ? 140f : 105f) * pulse,
                        isShrine ? s_shrineMote.WithAlpha(255) : s_crystalLightColor,
                        (0.45f + (0.4f * nightFactor)) * pulse));
                }
            }
        }
    }

    private static void DrawSkyBridgeAndHarborLanterns(
        GeometryBatch batch,
        ChunkWorld2D chunkWorld,
        List<PointLight> lights,
        float tileSize,
        float minX,
        float maxX,
        float minY,
        float maxY,
        float animTime,
        float nightFactor)
    {
        if (nightFactor < 0.08f)
        {
            return;
        }

        int minTx = (int)MathF.Floor(minX / tileSize) - 1;
        int maxTx = (int)MathF.Ceiling(maxX / tileSize) + 1;
        int minTy = (int)MathF.Floor(minY / tileSize) - 1;
        int maxTy = (int)MathF.Ceiling(maxY / tileSize) + 1;
        BuildingGrid buildings = chunkWorld.Buildings;

        for (int ty = minTy; ty <= maxTy; ty++)
        {
            for (int tx = minTx; tx <= maxTx; tx++)
            {
                if (!buildings.TryGetStructure(tx, ty, out StructureTile st) || st.IsDestroyed || st.Type != StructureType.RoofPillar)
                {
                    continue;
                }

                float pulse = 0.9f + (0.1f * MathF.Sin((animTime * 3.8f) + tx + ty));
                Vector2 lanternPos = new((tx + 0.5f) * tileSize, (ty + 0.25f) * tileSize);
                batch.FillRadialGradient(lanternPos, 11f * pulse, s_fireflyGlow.WithAlphaFactor(nightFactor), s_transparent, segments: 12);
                batch.FillCircle(lanternPos, 2.2f, s_pillarLanternColor.WithAlphaFactor(nightFactor), segments: 8);
                lights.Add(new PointLight(lanternPos, 115f * pulse, s_pillarLanternColor, 0.58f * nightFactor * pulse));
            }
        }
    }
}
