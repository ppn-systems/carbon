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
/// Renders soft multi-layered drifting clouds over <see cref="BiomeType.SkyAbyss"/> tiles in floating sky zones
/// such as Skyhaven, creating depth and motion beneath the island cliffs (ADR-050).
/// </summary>
internal static class SkyCloudRenderer
{
    private static readonly ColorRgba s_cloudCore = new(255, 255, 255, 145);
    private static readonly ColorRgba s_cloudMid = new(224, 242, 254, 95);
    private static readonly ColorRgba s_cloudEdge = new(224, 242, 254, 0);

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
        float driftX = animTime * 14f % 512f;
        float driftY = animTime * 4f % 512f;

        int cellSize = 192;
        int startCellX = (int)MathF.Floor((minX - driftX) / cellSize) - 1;
        int endCellX = (int)MathF.Ceiling((maxX - driftX) / cellSize) + 1;
        int startCellY = (int)MathF.Floor((minY - driftY) / cellSize) - 1;
        int endCellY = (int)MathF.Ceiling((maxY - driftY) / cellSize) + 1;

        for (int cy = startCellY; cy <= endCellY; cy++)
        {
            for (int cx = startCellX; cx <= endCellX; cx++)
            {
                uint h = ((uint)cx * 73856093u) ^ ((uint)cy * 19349663u) ^ 0x517CC1B7u;
                h ^= h >> 16;
                h *= 0x85EBCA6Bu;
                h ^= h >> 13;
                if ((h % 10u) >= 4u)
                {
                    continue;
                }

                float wx = (cx * cellSize) + ((h & 0x7Fu) * 1.1f) + driftX;
                float wy = (cy * cellSize) + (((h >> 7) & 0x7Fu) * 1.1f) + driftY;

                int tx = (int)MathF.Floor(wx / tileSize);
                int ty = (int)MathF.Floor(wy / tileSize);
                MapTile tile = chunkWorld.Generator.SampleTile(tx, ty);
                if (tile.Biome != BiomeType.SkyAbyss)
                {
                    continue;
                }

                float radius = 56f + ((h >> 14) & 0x1Fu);
                Vector2 center = new(wx, wy);
                batch.FillRadialGradient(center, radius * 1.25f, s_cloudMid, s_cloudEdge, segments: 20, scaleY: 0.58f);
                batch.FillRadialGradient(center + new Vector2(-radius * 0.25f, -4f), radius * 0.85f, s_cloudCore, s_cloudEdge, segments: 18, scaleY: 0.62f);
                batch.FillRadialGradient(center + new Vector2(radius * 0.28f, 2f), radius * 0.72f, s_cloudCore, s_cloudEdge, segments: 16, scaleY: 0.60f);
            }
        }
    }
}
