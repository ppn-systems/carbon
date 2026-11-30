// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Numerics;
using Carbon.Graphics.Batching.Common;
using Carbon.Graphics.Batching.Geometry;
using Carbon.Maps.Biomes;
using Carbon.Maps.Data;
using Carbon.Maps.Streaming;

namespace Carbon.Desktop.Rendering.World;

/// <summary>
/// Renders floating-sky atmosphere for <see cref="BiomeType.SkyAbyss"/> zones such as Skyhaven (ADR-050):
/// multi-layer drifting clouds, 3D floating-island underside rock strata &amp; aether crystal veins,
/// cascading sky waterfalls, and drifting sakura petals across the citadel.
/// </summary>
internal static class SkyCloudRenderer
{
    private static readonly ColorRgba s_deepCloud = new(96, 152, 236, 95);
    private static readonly ColorRgba s_cloudShadow = new(147, 197, 253, 95);
    private static readonly ColorRgba s_cloudBody = new(241, 245, 249, 185);
    private static readonly ColorRgba s_cloudHighlight = new(255, 255, 255, 225);

    private static readonly ColorRgba s_rockDeep = new(44, 58, 84, 245);
    private static readonly ColorRgba s_rockMid = new(71, 85, 115, 240);
    private static readonly ColorRgba s_rockLight = new(116, 134, 166, 220);
    private static readonly ColorRgba s_crystalCyan = new(56, 189, 248, 210);
    private static readonly ColorRgba s_vineGreen = new(34, 139, 78, 220);

    private static readonly ColorRgba s_waterfallCore = new(125, 211, 252, 215);
    private static readonly ColorRgba s_waterfallFoam = new(240, 249, 255, 235);
    private static readonly ColorRgba s_sakuraPetal = new(249, 168, 212, 200);
    private static readonly ColorRgba s_sakuraBright = new(252, 231, 243, 215);

    public static void DrawDriftingClouds(
        GeometryBatch batch,
        ChunkWorld2D chunkWorld,
        float tileSize,
        float minX,
        float maxX,
        float minY,
        float maxY,
        float animTime)
    {
        // 1. Distant deep-sky clouds drifting slowly beneath the island.
        DrawCloudGrid(batch, chunkWorld, tileSize, minX, maxX, minY, maxY, animTime, speedX: 4.5f, speedY: 1.4f, cellSize: 288, seedSalt: 0x3A19F2C1u, distant: true);

        // 2. 3D Floating Island Underside & Sky Waterfalls along southern land-to-SkyAbyss edges.
        DrawIslandUndersideAndWaterfalls(batch, chunkWorld, tileSize, minX, maxX, minY, maxY, animTime);

        // 3. Mid-layer billowing sunlit clouds over SkyAbyss.
        DrawCloudGrid(batch, chunkWorld, tileSize, minX, maxX, minY, maxY, animTime, speedX: 11f, speedY: 3.2f, cellSize: 224, seedSalt: 0x517CC1B7u, distant: false);

        // 4. Gentle drifting sakura petals over the island gardens.
        DrawSakuraPetals(batch, chunkWorld, tileSize, minX, maxX, minY, maxY, animTime);
    }

    private static void DrawCloudGrid(
        GeometryBatch batch,
        ChunkWorld2D chunkWorld,
        float tileSize,
        float minX,
        float maxX,
        float minY,
        float maxY,
        float animTime,
        float speedX,
        float speedY,
        int cellSize,
        uint seedSalt,
        bool distant)
    {
        float driftX = animTime * speedX % (cellSize * 4f);
        float driftY = animTime * speedY % (cellSize * 4f);

        int startCellX = (int)MathF.Floor((minX - driftX) / cellSize) - 1;
        int endCellX = (int)MathF.Ceiling((maxX - driftX) / cellSize) + 1;
        int startCellY = (int)MathF.Floor((minY - driftY) / cellSize) - 1;
        int endCellY = (int)MathF.Ceiling((maxY - driftY) / cellSize) + 1;

        for (int cy = startCellY; cy <= endCellY; cy++)
        {
            for (int cx = startCellX; cx <= endCellX; cx++)
            {
                uint h = ((uint)cx * 73856093u) ^ ((uint)cy * 19349663u) ^ seedSalt;
                h ^= h >> 16;
                h *= 0x85EBCA6Bu;
                h ^= h >> 13;
                if ((h % 10u) >= (distant ? 4u : 5u))
                {
                    continue;
                }

                float wx = (cx * cellSize) + ((h & 0x7Fu) * 1.3f) + driftX;
                float wy = (cy * cellSize) + (((h >> 7) & 0x7Fu) * 1.3f) + driftY;
                int tx = (int)MathF.Floor(wx / tileSize);
                int ty = (int)MathF.Floor(wy / tileSize);
                if (chunkWorld.Generator.SampleTile(tx, ty).Biome != BiomeType.SkyAbyss)
                {
                    continue;
                }

                float scale = (distant ? 1.15f : 0.88f) + (((h >> 14) & 0x0Fu) * 0.045f);
                Vector2 c = new(wx, wy);

                if (distant)
                {
                    batch.FillCircle(c + (new Vector2(-20f, 2f) * scale), 22f * scale, s_deepCloud, segments: 14);
                    batch.FillCircle(c + (new Vector2(22f, 4f) * scale), 20f * scale, s_deepCloud, segments: 14);
                    batch.FillCircle(c, 28f * scale, s_deepCloud, segments: 16);
                    continue;
                }

                batch.FillCircle(c + (new Vector2(4f, 10f) * scale), 26f * scale, s_cloudShadow, segments: 16);
                batch.FillCircle(c + (new Vector2(-24f, 12f) * scale), 20f * scale, s_cloudShadow, segments: 14);
                batch.FillCircle(c + (new Vector2(28f, 12f) * scale), 18f * scale, s_cloudShadow, segments: 14);

                batch.FillCircle(c + (new Vector2(-22f, 4f) * scale), 20f * scale, s_cloudBody, segments: 16);
                batch.FillCircle(c + (new Vector2(24f, 5f) * scale), 18f * scale, s_cloudBody, segments: 16);
                batch.FillCircle(c + (new Vector2(0f, -4f) * scale), 25f * scale, s_cloudBody, segments: 18);

                batch.FillCircle(c + (new Vector2(-18f, -1f) * scale), 14f * scale, s_cloudHighlight, segments: 14);
                batch.FillCircle(c + (new Vector2(-2f, -8f) * scale), 18f * scale, s_cloudHighlight, segments: 16);
                batch.FillCircle(c + (new Vector2(18f, -2f) * scale), 12f * scale, s_cloudHighlight, segments: 12);
            }
        }
    }

    private static void DrawIslandUndersideAndWaterfalls(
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
        int minTy = (int)MathF.Floor(minY / tileSize) - 2;
        int maxTy = (int)MathF.Ceiling(maxY / tileSize) + 1;

        for (int ty = minTy; ty <= maxTy; ty++)
        {
            for (int tx = minTx; tx <= maxTx; tx++)
            {
                MapTile tile = chunkWorld.Generator.SampleTile(tx, ty);
                if (tile.Biome == BiomeType.SkyAbyss)
                {
                    continue;
                }

                MapTile south = chunkWorld.Generator.SampleTile(tx, ty + 1);
                if (south.Biome != BiomeType.SkyAbyss)
                {
                    continue;
                }

                float x0 = tx * tileSize;
                float y0 = (ty + 1) * tileSize;

                float dropH = tileSize * 2.1f;
                if (tile.Biome == BiomeType.ShallowWater)
                {
                    // Cascading Sky Waterfall pouring into drifting mist below.
                    batch.FillRectangle(new RectangleF(x0 + 2f, y0 - 2f, tileSize - 4f, dropH), s_waterfallCore);
                    float flow = animTime * 42f % 14f;
                    for (float sy = flow; sy < dropH - 6f; sy += 14f)
                    {
                        batch.FillRectangle(new RectangleF(x0 + 5f, y0 + sy, 4f, 7f), s_waterfallFoam);
                        batch.FillRectangle(new RectangleF(x0 + tileSize - 10f, y0 + ((sy + 7f) % (dropH - 6f)), 3.5f, 6f), s_waterfallFoam);
                    }

                    float mistPulse = 1f + (0.12f * MathF.Sin((animTime * 4f) + tx));
                    Vector2 mistCenter = new(x0 + (tileSize * 0.5f), y0 + dropH);
                    batch.FillCircle(mistCenter, 15f * mistPulse, s_cloudBody, segments: 12);
                    batch.FillCircle(mistCenter + new Vector2(-10f, 3f), 11f * mistPulse, s_cloudHighlight, segments: 10);
                    batch.FillCircle(mistCenter + new Vector2(10f, 3f), 11f * mistPulse, s_cloudHighlight, segments: 10);
                    continue;
                }

                // 3D Floating Rock Strata Underside + Crystal Veins + Hanging Vines.
                uint h = ((uint)tx * 73856093u) ^ ((uint)ty * 19349663u);
                float spikeDepth = 28f + ((h & 0x7u) * 5f);
                float midX = x0 + (tileSize * 0.5f) + ((((h >> 4) & 0x3u) - 1.5f) * 3f);

                batch.FillTriangle(
                    new Vector2(x0, y0),
                    new Vector2(x0 + tileSize, y0),
                    new Vector2(midX, y0 + spikeDepth),
                    s_rockDeep);
                batch.FillTriangle(
                    new Vector2(x0 + 2f, y0),
                    new Vector2(x0 + (tileSize * 0.72f), y0),
                    new Vector2(midX - 2f, y0 + (spikeDepth * 0.68f)),
                    s_rockMid);
                batch.FillRectangle(new RectangleF(x0, y0 - 2f, tileSize, 5f), s_rockLight);

                if ((h % 7u) == 0u)
                {
                    Vector2 tip = new(midX, y0 + (spikeDepth * 0.75f));
                    batch.FillTriangle(
                        tip + new Vector2(-3.5f, -6f),
                        tip + new Vector2(3.5f, -6f),
                        tip + new Vector2(0f, 6f),
                        s_crystalCyan);
                }
                else if ((h % 5u) == 0u)
                {
                    float sway = MathF.Sin((animTime * 2.2f) + tx) * 2.5f;
                    batch.DrawLine(new Vector2(x0 + 7f, y0 + 2f), new Vector2(x0 + 7f + sway, y0 + 18f), s_vineGreen, 2.0f);
                }
            }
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
        float animTime)
    {
        int cellSize = 192;
        int startX = (int)MathF.Floor(minX / cellSize) - 1;
        int endX = (int)MathF.Ceiling(maxX / cellSize) + 1;
        int startY = (int)MathF.Floor(minY / cellSize) - 1;
        int endY = (int)MathF.Ceiling(maxY / cellSize) + 1;

        for (int cy = startY; cy <= endY; cy++)
        {
            for (int cx = startX; cx <= endX; cx++)
            {
                uint h = ((uint)cx * 2654435761u) ^ ((uint)cy * 2246822519u);
                if ((h & 1u) != 0u)
                {
                    continue;
                }

                float driftX = ((animTime * 18f) + (h & 0xFFu)) % cellSize;
                float driftY = ((animTime * 12f) + ((h >> 8) & 0xFFu)) % cellSize;
                float wx = (cx * cellSize) + driftX;
                float wy = (cy * cellSize) + driftY;

                int tx = (int)MathF.Floor(wx / tileSize);
                int ty = (int)MathF.Floor(wy / tileSize);
                BiomeType b = chunkWorld.Generator.SampleTile(tx, ty).Biome;
                if (b is not (BiomeType.BlossomWoods or BiomeType.LushPlains))
                {
                    continue;
                }

                float flutter = MathF.Sin((animTime * 3.8f) + cx + cy) * 4f;
                Vector2 p = new(wx + flutter, wy);
                batch.FillCircle(p, 2.3f, (h & 2u) == 0u ? s_sakuraPetal : s_sakuraBright, segments: 6);
            }
        }
    }
}
