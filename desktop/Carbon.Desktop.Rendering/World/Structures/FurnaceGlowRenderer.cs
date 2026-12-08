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

namespace Carbon.Desktop.Rendering.World.Structures;

/// <summary>
/// Lights every visible lit <see cref="StructureKind.Furnace"/> (ADR-053): a warm glow spilling from the firebox mouth, a
/// few sparks rising from the chimney and a flickering <see cref="PointLight"/>. The furnace body (and its glowing mouth)
/// is the structure art; "lit" is the structure's <see cref="DoorState.Open"/>, replicated by the server.
/// </summary>
internal static class FurnaceGlowRenderer
{
    private static readonly ColorRgba s_glowInner = new(255, 138, 40, 120);
    private static readonly ColorRgba s_glowOuter = new(255, 100, 20, 0);
    private static readonly ColorRgba s_spark = new(253, 224, 71, 235);
    private static readonly ColorRgba s_lightColor = new(255, 150, 70, 255);

    public static void DrawVisibleFurnaces(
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
        ArgumentNullException.ThrowIfNull(batch);
        ArgumentNullException.ThrowIfNull(chunkWorld);
        ArgumentNullException.ThrowIfNull(lights);

        int minTx = (int)MathF.Floor(minX / tileSize) - 1;
        int maxTx = (int)MathF.Ceiling(maxX / tileSize) + 1;
        int minTy = (int)MathF.Floor(minY / tileSize) - 1;
        int maxTy = (int)MathF.Ceiling(maxY / tileSize) + 2;

        BuildingGrid buildings = chunkWorld.Buildings;
        for (int ty = minTy; ty <= maxTy; ty++)
        {
            for (int tx = minTx; tx <= maxTx; tx++)
            {
                if (!buildings.TryGetStructure(tx, ty, out StructureTile st) ||
                    st.Type != StructureKind.Furnace ||
                    st.IsDestroyed ||
                    st.DoorState != DoorState.Open)
                {
                    continue;
                }

                DrawFurnace(batch, lights, tx, ty, tileSize, animTime);
            }
        }
    }

    private static void DrawFurnace(GeometryBatch batch, List<PointLight> lights, int tx, int ty, float tileSize, float animTime)
    {
        float phase = (tx * 0.61f) + (ty * 1.37f);
        float flicker = 0.9f + (0.08f * MathF.Sin((animTime * 9.3f) + phase)) + (0.05f * MathF.Cos((animTime * 15.1f) + phase));
        float scale = tileSize / 32f;

        // The firebox mouth sits low on the front face of the 32 x 32 art (see resources/art/structures/furnace.cvg.json).
        Vector2 mouth = new((tx * tileSize) + (16f * scale), (ty * tileSize) + (24f * scale));
        batch.FillRadialGradient(mouth + new Vector2(0f, 4f * scale), 26f * scale * flicker, s_glowInner, s_glowOuter, segments: 18);

        // Sparks drift up out of the chimney (top-right of the art).
        Vector2 chimney = new((tx * tileSize) + (23f * scale), (ty * tileSize) + (2f * scale));
        for (int i = 0; i < 3; i++)
        {
            float t = ((animTime * 1.2f) + (i * 0.33f) + (phase * 0.2f)) % 1f;
            float sx = MathF.Sin((t * 7f) + i + phase) * 2.5f * scale;
            float sy = -t * 18f * scale;
            byte alpha = (byte)(s_spark.A * (1f - t));
            float size = MathF.Max(1f, MathF.Round(1.5f * scale));
            batch.FillRectangle(new RectangleF(MathF.Round(chimney.X + sx), MathF.Round(chimney.Y + sy), size, size), s_spark with { A = alpha });
        }

        lights.Add(new PointLight(mouth, 120f * flicker, s_lightColor, 0.8f * flicker));
    }
}
