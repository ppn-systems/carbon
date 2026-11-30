// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Numerics;
using Carbon.Graphics.Batching.Common;
using Carbon.Graphics.Batching.Geometry;
using Carbon.Maps.Biomes;
using Carbon.Maps.Streaming;

namespace Carbon.Desktop.Rendering.World;

/// <summary>
/// Renders floating-sky atmosphere for <see cref="BiomeType.SkyAbyss"/> zones such as Skyhaven (ADR-050):
/// multi-layer drifting clouds, cascading sky waterfalls, and drifting sakura petals across the citadel.
/// </summary>
internal static class SkyCloudRenderer
{
    private static readonly ColorRgba s_deepCloud = new(96, 152, 236, 80);
    private static readonly ColorRgba s_cloudShadow = new(147, 197, 253, 90);
    private static readonly ColorRgba s_cloudBody = new(241, 245, 249, 180);
    private static readonly ColorRgba s_cloudHighlight = new(255, 255, 255, 220);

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
        ArgumentNullException.ThrowIfNull(batch);
        ArgumentNullException.ThrowIfNull(chunkWorld);

        DrawCloudGrid(batch, chunkWorld, tileSize, minX, maxX, minY, maxY, animTime, speedX: 4.5f, speedY: 1.4f, cellSize: 288, seedSalt: 0x3A19F2C1u, distant: true);
        DrawSkyWaterfalls(batch, chunkWorld, tileSize, minX, maxX, minY, maxY, animTime);
        DrawCloudGrid(batch, chunkWorld, tileSize, minX, maxX, minY, maxY, animTime, speedX: 11f, speedY: 3.2f, cellSize: 224, seedSalt: 0x517CC1B7u, distant: false);
        DrawSakuraPetals(batch, chunkWorld, tileSize, minX, maxX, minY, maxY, animTime);
    }

    /// <summary>Draws a layered multi-puff cloud cluster centered at <paramref name="center"/>.</summary>
    internal static void DrawCloudPuff(
        GeometryBatch batch,
        Vector2 center,
        float scale,
        ColorRgba shadow,
        ColorRgba body,
        ColorRgba highlight)
    {
        batch.FillCircle(center + (new Vector2(4f, 10f) * scale), 26f * scale, shadow, segments: 16);
        batch.FillCircle(center + (new Vector2(-24f, 12f) * scale), 20f * scale, shadow, segments: 14);
        batch.FillCircle(center + (new Vector2(28f, 12f) * scale), 18f * scale, shadow, segments: 14);

        batch.FillCircle(center + (new Vector2(-22f, 4f) * scale), 20f * scale, body, segments: 16);
        batch.FillCircle(center + (new Vector2(24f, 5f) * scale), 18f * scale, body, segments: 16);
        batch.FillCircle(center + (new Vector2(0f, -4f) * scale), 25f * scale, body, segments: 18);

        batch.FillCircle(center + (new Vector2(-18f, -1f) * scale), 14f * scale, highlight, segments: 14);
        batch.FillCircle(center + (new Vector2(-2f, -8f) * scale), 18f * scale, highlight, segments: 16);
        batch.FillCircle(center + (new Vector2(18f, -2f) * scale), 12f * scale, highlight, segments: 12);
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
        float driftX = animTime * speedX;
        float driftY = animTime * speedY;
        (int startCellX, int endCellX) = GetCellBounds(minX, maxX, driftX, cellSize);
        (int startCellY, int endCellY) = GetCellBounds(minY, maxY, driftY, cellSize);

        for (int cy = startCellY; cy <= endCellY; cy++)
        {
            for (int cx = startCellX; cx <= endCellX; cx++)
            {
                uint h = HashCell(cx, cy, seedSalt);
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
                Vector2 center = new(wx, wy);
                if (distant)
                {
                    DrawDistantCloudPuff(batch, center, scale);
                }
                else
                {
                    DrawCloudPuff(batch, center, scale, s_cloudShadow, s_cloudBody, s_cloudHighlight);
                }
            }
        }
    }

    private static void DrawDistantCloudPuff(GeometryBatch batch, Vector2 center, float scale)
    {
        batch.FillCircle(center + (new Vector2(-20f, 2f) * scale), 22f * scale, s_deepCloud, segments: 14);
        batch.FillCircle(center + (new Vector2(22f, 4f) * scale), 20f * scale, s_deepCloud, segments: 14);
        batch.FillCircle(center, 28f * scale, s_deepCloud, segments: 16);
    }

    private static void DrawSkyWaterfalls(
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
                if (chunkWorld.Generator.SampleTile(tx, ty).Biome != BiomeType.ShallowWater)
                {
                    continue;
                }

                if (chunkWorld.Generator.SampleTile(tx, ty + 1).Biome != BiomeType.SkyAbyss)
                {
                    continue;
                }

                DrawWaterfallCascade(batch, tx, ty, tileSize, animTime);
            }
        }
    }

    private static void DrawWaterfallCascade(GeometryBatch batch, int tx, int ty, float tileSize, float animTime)
    {
        float x0 = tx * tileSize;
        float y0 = (ty + 1) * tileSize;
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
        const int CellSize = 192;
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

                float driftX = ((animTime * 18f) + (h & 0xFFu)) % CellSize;
                float driftY = ((animTime * 12f) + ((h >> 8) & 0xFFu)) % CellSize;
                float wx = (cx * CellSize) + driftX;
                float wy = (cy * CellSize) + driftY;

                int tx = (int)MathF.Floor(wx / tileSize);
                int ty = (int)MathF.Floor(wy / tileSize);
                BiomeType b = chunkWorld.Generator.SampleTile(tx, ty).Biome;
                if (b is not (BiomeType.BlossomWoods or BiomeType.LushPlains))
                {
                    continue;
                }

                float flutter = MathF.Sin((animTime * 3.8f) + cx + cy) * 4f;
                batch.FillCircle(new Vector2(wx + flutter, wy), 2.3f, (h & 2u) == 0u ? s_sakuraPetal : s_sakuraBright, segments: 6);
            }
        }
    }
}
