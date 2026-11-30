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
/// multi-layer drifting clouds, continuous 2.5D floating-island cliff shadow &amp; cloud skirt,
/// cascading sky waterfalls, and drifting sakura petals across the citadel.
/// </summary>
internal static class SkyCloudRenderer
{
    private static readonly ColorRgba s_deepCloud = new(96, 152, 236, 80);
    private static readonly ColorRgba s_cloudShadow = new(147, 197, 253, 90);
    private static readonly ColorRgba s_cloudBody = new(241, 245, 249, 180);
    private static readonly ColorRgba s_cloudHighlight = new(255, 255, 255, 220);

    private static readonly ColorRgba s_cliffWallUpper = new(71, 85, 105, 245);
    private static readonly ColorRgba s_cliffWallLower = new(42, 54, 76, 235);
    private static readonly ColorRgba s_cliffMistInner = new(226, 240, 255, 145);
    private static readonly ColorRgba s_cliffMistOuter = new(226, 240, 255, 0);

    private static readonly ColorRgba s_waterfallCore = new(96, 185, 242, 220);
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

        // 2. Continuous 2.5D floating-island cliff face, cloud mist skirt, and sky waterfalls.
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

                if (tile.Biome == BiomeType.ShallowWater)
                {
                    float dropH = tileSize * 2.1f;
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

                // Continuous, smooth 2.5D floating cliff strata + soft cloud-mist skirt underneath.
                batch.FillRectangle(new RectangleF(x0, y0, tileSize + 0.5f, 10f), s_cliffWallUpper);
                batch.FillRectangle(new RectangleF(x0, y0 + 10f, tileSize + 0.5f, 8f), s_cliffWallLower);
                batch.FillRadialGradient(new Vector2(x0 + (tileSize * 0.5f), y0 + 20f), 22f, s_cliffMistInner, s_cliffMistOuter, segments: 12, scaleY: 0.45f);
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
