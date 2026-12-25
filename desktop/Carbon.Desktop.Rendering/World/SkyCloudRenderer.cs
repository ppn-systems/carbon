// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Collections.Generic;
using System.Numerics;
using Carbon.Desktop.Rendering.Atmospherics;
using Carbon.Graphics.Batching.Common;
using Carbon.Graphics.Batching.Geometry;
using Carbon.Maps.Biomes;
using Carbon.Maps.Data;
using Carbon.Maps.Props;
using Carbon.Maps.Streaming;

namespace Carbon.Desktop.Rendering.World;

/// <summary>
/// Renders floating-sky atmosphere and island underside geometry for <see cref="BiomeKind.SkyAbyss"/> zones such as
/// Skyhaven (ADR-050): day/dusk/night sky washes &amp; twinkling stars, multi-layer parallax drifting clouds, jagged
/// underside rock spires with trailing vines &amp; bobbing shards, rainbow sky waterfalls, overhead sakura petals, and
/// glowing crystal motes. Steady-state rendering allocates zero heap memory.
/// </summary>
internal static class SkyCloudRenderer
{
    private static readonly ColorRgba s_deepCloudDay = new(165, 206, 250, 56);
    private static readonly ColorRgba s_cloudShadowDay = new(148, 195, 245, 76);
    private static readonly ColorRgba s_cloudBodyDay = new(246, 250, 255, 160);
    private static readonly ColorRgba s_cloudHighlightDay = new(255, 255, 255, 195);

    private static readonly ColorRgba s_deepCloudWarm = new(242, 168, 152, 62);
    private static readonly ColorRgba s_cloudShadowWarm = new(218, 146, 158, 82);
    private static readonly ColorRgba s_cloudBodyWarm = new(255, 224, 202, 168);
    private static readonly ColorRgba s_cloudHighlightWarm = new(255, 245, 220, 200);

    private static readonly ColorRgba s_deepCloudNight = new(44, 64, 118, 56);
    private static readonly ColorRgba s_cloudShadowNight = new(56, 80, 142, 74);
    private static readonly ColorRgba s_cloudBodyNight = new(132, 158, 212, 142);
    private static readonly ColorRgba s_cloudHighlightNight = new(186, 206, 245, 175);

    private static readonly ColorRgba s_mistWisp = new(255, 255, 255, 42);
    private static readonly ColorRgba s_dawnHorizonGlow = new(255, 176, 128, 56);
    private static readonly ColorRgba s_nightVoidWash = new(16, 26, 58, 92);
    private static readonly ColorRgba s_starBright = new(240, 248, 255, 215);
    private static readonly ColorRgba s_starSoft = new(190, 220, 255, 145);
    private static readonly ColorRgba s_birdWing = new(71, 96, 138, 145);

    private static readonly ColorRgba s_keelTop = new(82, 66, 58, 248);
    private static readonly ColorRgba s_keelUpper = new(68, 76, 98, 246);
    private static readonly ColorRgba s_keelFacet = new(102, 116, 144, 232);
    private static readonly ColorRgba s_keelMid = new(52, 64, 88, 220);
    private static readonly ColorRgba s_keelDark = new(40, 52, 76, 185);
    private static readonly ColorRgba s_keelMist = new(96, 138, 200, 0);
    private static readonly ColorRgba s_keelMistPuff = new(238, 246, 255, 76);
    private static readonly ColorRgba s_spireCrystal = new(125, 211, 252, 195);
    private static readonly ColorRgba s_vineColor = new(34, 139, 76, 205);
    private static readonly ColorRgba s_vineBlossom = new(244, 114, 182, 220);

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
        DrawSkyWaterfalls(batch, chunkWorld, tileSize, minX, maxX, minY, maxY, animTime, cloudBody, cloudHighlight, nightFactor, rainIntensity);
        DrawCloudGrid(batch, chunkWorld, tileSize, minX, maxX, minY, maxY, cameraPos, animTime, parallax: 0.40f, speedX: 14.5f, speedY: 3.4f, cellSize: 310, seedSalt: 0x7A2B9C11u, distant: true, s_mistWisp, cloudShadow, cloudBody, cloudHighlight);
    }

    private const int PetalCellSize = 176;
    private const float PetalDriftPerSecond = 16f;

    /// <summary>
    /// Advances how far the wind has carried the petals, wrapped to their cell. It is integrated per frame, so a change
    /// in wind changes their speed without moving them.
    /// </summary>
    public static float AdvancePetalDrift(float drift, float windStrength, float dt) =>
        (drift + (PetalDriftPerSecond * windStrength * dt)) % PetalCellSize;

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
        float rainIntensity,
        float petalDrift,
        ReadOnlySpan<(int Tx, int Ty)> roofPillars = default)
    {
        ArgumentNullException.ThrowIfNull(batch);
        ArgumentNullException.ThrowIfNull(chunkWorld);
        ArgumentNullException.ThrowIfNull(lights);

        DrawSakuraPetals(batch, chunkWorld, tileSize, minX, maxX, minY, maxY, animTime, petalDrift);
        DrawGardenMotesAndFireflies(batch, chunkWorld, lights, tileSize, minX, maxX, minY, maxY, animTime, nightFactor, rainIntensity);
        DrawCrystalAndShrineAtmosphere(batch, chunkWorld, lights, tileSize, minX, maxX, minY, maxY, animTime, nightFactor);
        DrawSkyBridgeAndHarborLanterns(batch, roofPillars, lights, tileSize, minX, maxX, minY, maxY, animTime, nightFactor);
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

        batch.FillRadialGradient(center + (new Vector2(4f, 7f) * scale), 42f * scale, shadow, shadowOuter, segments: 18, scaleY: 0.46f);
        batch.FillRadialGradient(center + (new Vector2(-26f, 8f) * scale), 30f * scale, shadow, shadowOuter, segments: 14, scaleY: 0.46f);
        batch.FillRadialGradient(center + (new Vector2(30f, 8f) * scale), 28f * scale, shadow, shadowOuter, segments: 14, scaleY: 0.46f);

        batch.FillRadialGradient(center + (new Vector2(-24f, 2f) * scale), 33f * scale, body, bodyOuter, segments: 16, scaleY: 0.50f);
        batch.FillRadialGradient(center + (new Vector2(26f, 2f) * scale), 30f * scale, body, bodyOuter, segments: 16, scaleY: 0.50f);
        batch.FillRadialGradient(center + (new Vector2(0f, -2f) * scale), 39f * scale, body, bodyOuter, segments: 20, scaleY: 0.52f);

        batch.FillRadialGradient(center + (new Vector2(-18f, -2f) * scale), 22f * scale, highlight, highlightOuter, segments: 14, scaleY: 0.48f);
        batch.FillRadialGradient(center + (new Vector2(0f, -6f) * scale), 28f * scale, highlight, highlightOuter, segments: 16, scaleY: 0.48f);
        batch.FillRadialGradient(center + (new Vector2(20f, -2f) * scale), 20f * scale, highlight, highlightOuter, segments: 14, scaleY: 0.48f);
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
                int runStart = int.MinValue;
                float y = ty * tileSize;
                for (int tx = minTx; tx <= maxTx; tx++)
                {
                    bool isAbyss = chunkWorld.Generator.SampleTile(tx, ty).Biome == BiomeKind.SkyAbyss;
                    if (isAbyss)
                    {
                        if (runStart == int.MinValue)
                        {
                            runStart = tx;
                        }
                    }
                    else if (runStart != int.MinValue)
                    {
                        batch.FillRectangle(new RectangleF(runStart * tileSize, y, (tx - runStart) * tileSize, tileSize), wash);
                        runStart = int.MinValue;
                    }
                }

                if (runStart != int.MinValue)
                {
                    batch.FillRectangle(new RectangleF(runStart * tileSize, y, (maxTx + 1 - runStart) * tileSize, tileSize), wash);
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
                if (chunkWorld.Generator.SampleTile(tx, ty).Biome != BiomeKind.SkyAbyss)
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
                if (chunkWorld.Generator.SampleTile(tx, ty).Biome != BiomeKind.SkyAbyss)
                {
                    continue;
                }

                float scale = (distant ? 1.25f : 0.92f) + (((h >> 14) & 0x0Fu) * 0.055f);
                float radiusX = (distant ? 62f : 58f) * scale;
                float radiusY = (distant ? 36f : 34f) * scale;
                if (!IsOpenSkyForCloud(chunkWorld, tileSize, wx, wy, radiusX, radiusY))
                {
                    continue;
                }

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

    private static bool IsOpenSkyForCloud(ChunkWorld2D chunkWorld, float tileSize, float wx, float wy, float radiusX, float radiusY)
    {
        int clearX = (int)MathF.Ceiling(radiusX / tileSize);
        int clearY = (int)MathF.Ceiling(radiusY / tileSize);
        int tx = (int)MathF.Floor(wx / tileSize);
        int ty = (int)MathF.Floor(wy / tileSize);

        for (int dy = -clearY; dy <= clearY; dy++)
        {
            for (int dx = -clearX; dx <= clearX; dx++)
            {
                if (chunkWorld.Generator.SampleTile(tx + dx, ty + dy).Biome != BiomeKind.SkyAbyss)
                {
                    return false;
                }
            }
        }

        return true;
    }

    private static void DrawDistantCloudPuff(GeometryBatch batch, Vector2 center, float scale, ColorRgba color)
    {
        ColorRgba outer = color.WithAlpha(0);
        batch.FillRadialGradient(center + (new Vector2(-28f, 2f) * scale), 38f * scale, color, outer, segments: 14, scaleY: 0.44f);
        batch.FillRadialGradient(center + (new Vector2(30f, 3f) * scale), 34f * scale, color, outer, segments: 14, scaleY: 0.44f);
        batch.FillRadialGradient(center, 48f * scale, color, outer, segments: 18, scaleY: 0.46f);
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
                if (chunkWorld.Generator.SampleTile(tx, ty).Biome != BiomeKind.SkyAbyss)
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

    internal static void DrawFloatingIslandUnderside(
        GeometryBatch batch,
        ChunkWorld2D chunkWorld,
        float tileSize,
        float minX,
        float maxX,
        float minY,
        float maxY,
        float animTime)
    {
        int minTx = (int)MathF.Floor(minX / tileSize) - 3;
        int maxTx = (int)MathF.Ceiling(maxX / tileSize) + 3;
        int minTy = (int)MathF.Floor(minY / tileSize) - 4;
        int maxTy = (int)MathF.Ceiling(maxY / tileSize) + 2;

        for (int ty = minTy; ty <= maxTy; ty++)
        {
            int tx = minTx;
            while (tx <= maxTx)
            {
                if (!IsLandSouthernEdge(chunkWorld, tx, ty, out MapTile edgeTile, out bool diagonalEast, out bool diagonalWest))
                {
                    tx++;
                    continue;
                }

                if (diagonalEast ^ diagonalWest)
                {
                    DrawDiagonalCornerUnderbelly(batch, tx, ty, tileSize, diagonalEast);
                    tx++;
                    continue;
                }

                // A tooth covers the straight edge inside its own columns, found from the world and never from the view.
                (int start, int end) = RockToothColumns(tx, ty);
                int first = tx;
                while (first > start && IsStraightSouthernEdge(chunkWorld, first - 1, ty))
                {
                    first--;
                }

                int last = tx;
                while (last < end && IsStraightSouthernEdge(chunkWorld, last + 1, ty))
                {
                    last++;
                }

                BiomeKind biome = first == tx ? edgeTile.Biome : chunkWorld.Generator.SampleTile(first, ty).Biome;
                DrawRockTooth(batch, chunkWorld, first, last, ty, HashCell(start, ty, 0x2F41A9C7u), tileSize, biome, animTime);
                tx = last + 1;
            }
        }
    }

    // Each row is cut into blocks of five columns and each block into a tooth of two and one of three.
    private static (int Start, int End) RockToothColumns(int tx, int ty)
    {
        const int Block = 5;
        int block = (int)MathF.Floor(tx / (float)Block);
        int blockStart = block * Block;
        int split = blockStart + 2 + (int)(HashCell(block, ty, 0x5D1E7A33u) & 1u);
        return tx < split ? (blockStart, split - 1) : (split, blockStart + Block - 1);
    }

    private static bool IsStraightSouthernEdge(ChunkWorld2D chunkWorld, int tx, int ty) =>
        IsLandSouthernEdge(chunkWorld, tx, ty, out _, out bool diagonalEast, out bool diagonalWest) && !(diagonalEast ^ diagonalWest);

    private static bool IsLandSouthernEdge(
        ChunkWorld2D chunkWorld,
        int tx,
        int ty,
        out MapTile tile,
        out bool diagonalEast,
        out bool diagonalWest)
    {
        tile = chunkWorld.Generator.SampleTile(tx, ty);
        diagonalEast = false;
        diagonalWest = false;
        if (tile.Biome is BiomeKind.SkyAbyss or BiomeKind.ShallowWater or BiomeKind.DeepOcean)
        {
            return false;
        }

        if (chunkWorld.Generator.SampleTile(tx, ty + 1).Biome != BiomeKind.SkyAbyss)
        {
            return false;
        }

        MapTile north = chunkWorld.Generator.SampleTile(tx, ty - 1);
        if (north.HeightLevel == tile.HeightLevel)
        {
            diagonalEast = chunkWorld.Generator.SampleTile(tx + 1, ty).HeightLevel < tile.HeightLevel;
            diagonalWest = chunkWorld.Generator.SampleTile(tx - 1, ty).HeightLevel < tile.HeightLevel;
        }

        return true;
    }

    private static void DrawDiagonalCornerUnderbelly(
        GeometryBatch batch,
        int tx,
        int ty,
        float tileSize,
        bool diagonalEast)
    {
        float x0 = tx * tileSize;
        float y0 = (ty + 1) * tileSize;
        float shelfDrop = tileSize * 0.36f;
        float mistDrop = tileSize * 0.88f;

        Vector2 leftTop = diagonalEast ? new Vector2(x0, y0 - 1f) : new Vector2(x0, y0 - tileSize - 1f);
        Vector2 rightTop = diagonalEast ? new Vector2(x0 + tileSize, y0 - tileSize - 1f) : new Vector2(x0 + tileSize, y0 - 1f);
        Vector2 leftShelf = leftTop + new Vector2(0f, shelfDrop + 1f);
        Vector2 rightShelf = rightTop + new Vector2(0f, shelfDrop + 1f);
        Vector2 leftMist = leftTop + new Vector2(0f, mistDrop + 1f);
        Vector2 rightMist = rightTop + new Vector2(0f, mistDrop + 1f);

        batch.FillTriangle(leftTop, rightTop, rightShelf, s_keelTop, s_keelTop, s_keelUpper);
        batch.FillTriangle(leftTop, rightShelf, leftShelf, s_keelTop, s_keelUpper, s_keelUpper);
        batch.FillTriangle(leftShelf, rightShelf, rightMist, s_keelFacet, s_keelFacet, s_keelMist);
        batch.FillTriangle(leftShelf, rightMist, leftMist, s_keelFacet, s_keelMist, s_keelMist);
    }

    private static void DrawRockTooth(
        GeometryBatch batch,
        ChunkWorld2D chunkWorld,
        int first,
        int last,
        int ty,
        uint h,
        float tileSize,
        BiomeKind edgeBiome,
        float animTime)
    {
        float yTop = ((ty + 1) * tileSize) - 1f;
        float bandDepth = tileSize * 0.36f;
        float lx = first * tileSize;
        float rx = (last + 1) * tileSize;
        float spanW = rx - lx;
        bool leftOuter = chunkWorld.Generator.SampleTile(first - 1, ty).Biome == BiomeKind.SkyAbyss;
        bool rightOuter = chunkWorld.Generator.SampleTile(last + 1, ty).Biome == BiomeKind.SkyAbyss;
        float leftBevel = leftOuter ? tileSize * 0.28f : 0f;
        float rightBevel = rightOuter ? tileSize * 0.28f : 0f;

        // Upper grounded rock shelf directly hugging the cliff face (no sawtooth teeth).
        Vector2 tl = new(lx, yTop);
        Vector2 tr = new(rx, yTop);
        Vector2 bl = new(lx + leftBevel, yTop + bandDepth);
        Vector2 br = new(rx - rightBevel, yTop + bandDepth);
        batch.FillTriangle(tl, tr, br, s_keelTop, s_keelTop, s_keelUpper);
        batch.FillTriangle(tl, br, bl, s_keelTop, s_keelUpper, s_keelUpper);

        // Broad tapered rock crag belly smoothly dissolving into atmospheric sky haze.
        float lobeDepth = tileSize * (0.95f + (((h >> 4) & 0x0Fu) / 15f * 0.72f));
        float tipX = lx + (spanW * (0.36f + (((h >> 8) & 0x0Fu) / 15f * 0.28f)));
        Vector2 cragTip = new(tipX, yTop + bandDepth + lobeDepth);
        Vector2 midBottom = Vector2.Lerp(bl, br, 0.5f);

        batch.FillTriangle(bl, midBottom, cragTip, s_keelFacet, s_keelMid, s_keelMist);
        batch.FillTriangle(midBottom, br, cragTip, s_keelMid, s_keelDark, s_keelMist);

        if (edgeBiome == BiomeKind.AlpinePeaks && (h % 3u) == 0u)
        {
            Vector2 cBase = Vector2.Lerp(bl, midBottom, 0.45f);
            Vector2 cTip = Vector2.Lerp(cBase, cragTip, 0.52f);
            batch.FillTriangle(cBase + new Vector2(-3f, 0f), cBase + new Vector2(3f, 0f), cTip, s_spireCrystal, s_spireCrystal, s_keelMist);
        }

        if ((h & 3u) == 0u && spanW >= tileSize * 1.8f)
        {
            batch.FillRadialGradient(cragTip + new Vector2(0f, -4f), tileSize * 0.95f, s_keelMistPuff, s_transparent, segments: 12, scaleY: 0.48f);
        }

        if (edgeBiome is BiomeKind.LushPlains or BiomeKind.BlossomWoods && ((h >> 12) % 3u) == 0u)
        {
            float sway = MathF.Sin((animTime * 1.8f) + (first * 0.6f)) * 2.6f;
            float vineX = lx + (spanW * 0.5f);
            float vineLen = tileSize * (0.55f + (((h >> 15) & 3u) * 0.14f));
            Vector2 vStart = new(vineX, yTop);
            Vector2 vEnd = new(vineX + sway, yTop + vineLen);
            batch.DrawLine(vStart, vEnd, s_vineColor, 1.6f);
            if (edgeBiome == BiomeKind.BlossomWoods)
            {
                batch.FillCircle(vEnd, 2.0f, s_vineBlossom, segments: 6);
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
                if (chunkWorld.Generator.SampleTile(tx, ty).Biome != BiomeKind.ShallowWater)
                {
                    continue;
                }

                if (chunkWorld.Generator.SampleTile(tx, ty + 1).Biome != BiomeKind.SkyAbyss)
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
        float petalDrift)
    {
        const int CellSize = PetalCellSize;
        (int startX, int endX) = GetCellBounds(minX, maxX, 0f, CellSize);
        (int startY, int endY) = GetCellBounds(minY, maxY, 0f, CellSize);
        for (int cy = startY; cy <= endY; cy++)
        {
            for (int cx = startX; cx <= endX; cx++)
            {
                uint h = HashCell(cx, cy, 0x9E3779B9u);
                if ((h & 1u) != 0u)
                {
                    continue;
                }

                float driftX = (petalDrift + (h & 0xFFu)) % CellSize;
                float driftY = ((animTime * 11f) + ((h >> 8) & 0xFFu)) % CellSize;
                float wx = (cx * CellSize) + driftX;
                float wy = (cy * CellSize) + driftY;

                int tx = (int)MathF.Floor(wx / tileSize);
                int ty = (int)MathF.Floor(wy / tileSize);
                BiomeKind b = chunkWorld.Generator.SampleTile(tx, ty).Biome;
                if (b is not (BiomeKind.BlossomWoods or BiomeKind.LushPlains))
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
                BiomeKind b = chunkWorld.Generator.SampleTile(tx, ty).Biome;
                if (b is not (BiomeKind.BlossomWoods or BiomeKind.LushPlains or BiomeKind.ShallowWater))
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
        float tileSize,
        float minX,
        float maxX,
        float minY,
        float maxY,
        float animTime,
        float nightFactor)
    {
        foreach (Chunk2D chunk in chunkWorld.ActiveChunks)
        {
            chunk.GetBounds(tileSize, out float cMinX, out float cMinY, out float cMaxX, out float cMaxY);
            if (cMaxX + 96f < minX || cMinX - 96f > maxX || cMaxY + 96f < minY || cMinY - 96f > maxY)
            {
                continue;
            }

            for (int i = 0; i < chunk.Props.Count; i++)
            {
                MapProp prop = chunk.Props[i];
                if (prop.Destructibility.IsDestroyed)
                {
                    continue;
                }

                if (prop.Type is not (MapPropKind.CrystalCluster or MapPropKind.GlacialCrystal or MapPropKind.AncientShrine))
                {
                    continue;
                }

                float px = prop.WorldPositionX;
                float py = prop.WorldPositionY;
                if (px + 96f < minX || px - 96f > maxX || py + 96f < minY || py - 96f > maxY)
                {
                    continue;
                }

                bool isShrine = prop.Type == MapPropKind.AncientShrine;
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
        ReadOnlySpan<(int Tx, int Ty)> pillars,
        List<PointLight> lights,
        float tileSize,
        float minX,
        float maxX,
        float minY,
        float maxY,
        float animTime,
        float nightFactor)
    {
        if (nightFactor < 0.08f || pillars.IsEmpty)
        {
            return;
        }

        int minTx = (int)MathF.Floor(minX / tileSize) - 1;
        int maxTx = (int)MathF.Ceiling(maxX / tileSize) + 1;
        int minTy = (int)MathF.Floor(minY / tileSize) - 1;
        int maxTy = (int)MathF.Ceiling(maxY / tileSize) + 1;

        for (int i = 0; i < pillars.Length; i++)
        {
            (int tx, int ty) = pillars[i];
            if (tx < minTx || tx > maxTx || ty < minTy || ty > maxTy)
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
