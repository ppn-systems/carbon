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
/// Renders volumetric multi-puff drifting clouds over <see cref="BiomeType.SkyAbyss"/> tiles in floating sky zones
/// such as Skyhaven (ADR-050).
/// </summary>
internal static class SkyCloudRenderer
{
    private static readonly ColorRgba s_cloudShadow = new(147, 197, 253, 85);
    private static readonly ColorRgba s_cloudBody = new(241, 245, 249, 175);
    private static readonly ColorRgba s_cloudHighlight = new(255, 255, 255, 215);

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
        float driftX = animTime * 10f % 640f;
        float driftY = animTime * 3f % 640f;

        int cellSize = 224;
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
                if ((h % 10u) >= 5u)
                {
                    continue;
                }

                float wx = (cx * cellSize) + ((h & 0x7Fu) * 1.2f) + driftX;
                float wy = (cy * cellSize) + (((h >> 7) & 0x7Fu) * 1.2f) + driftY;

                int tx = (int)MathF.Floor(wx / tileSize);
                int ty = (int)MathF.Floor(wy / tileSize);
                MapTile tile = chunkWorld.Generator.SampleTile(tx, ty);
                if (tile.Biome != BiomeType.SkyAbyss)
                {
                    continue;
                }

                float scale = 0.85f + (((h >> 14) & 0x0Fu) * 0.04f);
                Vector2 c = new(wx, wy);

                // Soft under-shadow puff
                batch.FillCircle(c + (new Vector2(4f, 10f) * scale), 26f * scale, s_cloudShadow, segments: 18);
                batch.FillCircle(c + (new Vector2(-24f, 12f) * scale), 20f * scale, s_cloudShadow, segments: 16);
                batch.FillCircle(c + (new Vector2(28f, 12f) * scale), 18f * scale, s_cloudShadow, segments: 16);

                // Main billowing cloud cluster
                batch.FillCircle(c + (new Vector2(-22f, 4f) * scale), 20f * scale, s_cloudBody, segments: 18);
                batch.FillCircle(c + (new Vector2(24f, 5f) * scale), 18f * scale, s_cloudBody, segments: 18);
                batch.FillCircle(c + (new Vector2(0f, -4f) * scale), 25f * scale, s_cloudBody, segments: 20);

                // Sunlit top-left highlights
                batch.FillCircle(c + (new Vector2(-18f, -1f) * scale), 14f * scale, s_cloudHighlight, segments: 16);
                batch.FillCircle(c + (new Vector2(-2f, -8f) * scale), 18f * scale, s_cloudHighlight, segments: 18);
                batch.FillCircle(c + (new Vector2(18f, -2f) * scale), 12f * scale, s_cloudHighlight, segments: 14);
            }
        }
    }
}
