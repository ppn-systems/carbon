// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Diagnostics;
using System.Numerics;
using Carbon.Contracts.Maps;
using Carbon.Desktop.Abstractions.World;
using Carbon.Desktop.Abstractions.World.Farming;
using Carbon.Graphics.Batching.Common;
using Carbon.Graphics.Batching.Geometry;
using Carbon.Maps.Building.Structures;
using Carbon.Maps.Farming;
using Carbon.Maps.Streaming;

namespace Carbon.Desktop.Rendering.World;

/// <summary>
/// The crops on the farm plots in view (ADR-103), drawn on the ground under everyone: four stages for each of the six
/// crops, three plants to a plot, darker soil where it is watered. Allocation-free.
/// </summary>
internal static class FarmPlotRenderer
{
    private static readonly ColorRgba s_outline = new(30, 26, 18, 255);
    private static readonly ColorRgba s_wet = new(20, 12, 8, 90);
    private static readonly ColorRgba s_drop = new(125, 200, 255, 220);
    private static readonly ColorRgba s_stem = new(58, 138, 60, 255);
    private static readonly ColorRgba s_leaf = new(92, 182, 76, 255);

    /// <summary>Draws the plots whose tiles lie in the given world rectangle.</summary>
    public static void Draw(GeometryBatch batch, IWorldReadModel world, ChunkWorld2D chunks, float minX, float minY, float maxX, float maxY, float time)
    {
        if (world.FarmPlots is not { } plots)
        {
            return;
        }

        float tile = chunks.TileSize;
        double now = Stopwatch.GetElapsedTime(0).TotalSeconds;
        int lastX = (int)MathF.Floor(maxX / tile);
        int lastY = (int)MathF.Floor(maxY / tile);
        for (int y = (int)MathF.Floor(minY / tile); y <= lastY; y++)
        {
            for (int x = (int)MathF.Floor(minX / tile); x <= lastX; x++)
            {
                if (!chunks.Buildings.TryGetStructure(x, y, out StructureTile structure) || structure.IsDestroyed)
                {
                    continue;
                }

                if (FarmingRules.IsSprinkler(structure.Type))
                {
                    DrawSpray(batch, new Vector2((x + 0.5f) * tile, (y + 0.25f) * tile), plots.Rules?.SprinklerRadiusOf(structure.Type) ?? 1, tile, time);
                    continue;
                }

                if (structure.Type != StructureKind.FarmPlot || !plots.TryGet(x, y, now, out FarmPlotView plot))
                {
                    continue;
                }

                DrawPlot(batch, in plot, new Vector2(x * tile, y * tile), tile / 32f, time);
            }
        }
    }

    // Drops flying out from the head to the edge of the ground it waters.
    private static void DrawSpray(GeometryBatch batch, Vector2 head, int radius, float tile, float time)
    {
        const int Jets = 8;
        const int Drops = 3;
        float reach = (radius + 0.4f) * tile;
        for (int jet = 0; jet < Jets; jet++)
        {
            (float sin, float cos) = MathF.SinCos((jet * MathF.Tau / Jets) + (time * 0.5f));
            for (int drop = 0; drop < Drops; drop++)
            {
                float t = ((time * 0.9f) + (drop / (float)Drops) + (jet * 0.13f)) % 1f;
                float lift = 4f * t * (1f - t) * tile * 0.35f;
                Vector2 at = head + new Vector2(cos * reach * t, (sin * reach * t) - lift);
                batch.FillCircle(at, (1.6f - t) * tile / 32f, s_drop, 6);
            }
        }
    }

    private static void DrawPlot(GeometryBatch batch, in FarmPlotView plot, Vector2 origin, float unit, float time)
    {
        if (plot.Watered)
        {
            batch.FillRectangle(new(origin.X + (3f * unit), origin.Y + (3f * unit), 26f * unit, 26f * unit), s_wet);
            batch.FillCircle(origin + (new Vector2(27f, 6f) * unit), 2f * unit, s_drop, 8);
        }

        if (plot.Crop == CropKind.None)
        {
            return;
        }

        float sway = MathF.Sin((time * 1.6f) + (plot.TileX * 0.7f) + plot.TileY) * 0.6f * unit;
        DrawPlant(batch, plot.Crop, plot.Stage, origin + (new Vector2(9f, 16f) * unit), unit, sway);
        DrawPlant(batch, plot.Crop, plot.Stage, origin + (new Vector2(23f, 17f) * unit), unit, -sway);
        DrawPlant(batch, plot.Crop, plot.Stage, origin + (new Vector2(16f, 27f) * unit), unit, sway);
    }

    private static void DrawPlant(GeometryBatch batch, CropKind crop, int stage, Vector2 root, float u, float sway)
    {
        if (stage == 0)
        {
            batch.DrawLine(root, root + new Vector2(-2.5f * u, -3.5f * u), s_leaf, 1.6f * u);
            batch.DrawLine(root, root + new Vector2(2.5f * u, -3.5f * u), s_leaf, 1.6f * u);
            return;
        }

        float height = (stage == 1 ? 7f : 11f) * u;
        Vector2 top = root + new Vector2(sway, -height);
        switch (crop)
        {
            case CropKind.Wheat:
                ColorRgba straw = stage == 3 ? new ColorRgba(232, 190, 70, 255) : s_stem;
                for (int i = -1; i <= 1; i++)
                {
                    Vector2 ear = top + new Vector2(i * 3.5f * u, i == 0 ? -1.5f * u : 0f);
                    batch.DrawLine(root, ear, straw, 1.2f * u);
                    if (stage >= 2)
                    {
                        batch.FillCircle(ear, (stage == 3 ? 2.2f : 1.4f) * u, stage == 3 ? new ColorRgba(250, 214, 96, 255) : s_leaf, 8);
                    }
                }

                break;
            case CropKind.Carrot:
                for (int i = -1; i <= 1; i++)
                {
                    batch.DrawLine(root, top + new Vector2(i * 4f * u, MathF.Abs(i) * 2f * u), s_leaf, 1.4f * u);
                }

                if (stage == 3)
                {
                    batch.FillCircle(root, 3.4f * u, s_outline, 10);
                    batch.FillCircle(root, 2.5f * u, new ColorRgba(249, 128, 36, 255), 10);
                }

                break;
            case CropKind.Potato:
                Bush(batch, top, root, u, stage, new ColorRgba(70, 140, 66, 255));
                if (stage == 3)
                {
                    batch.FillCircle(top + new Vector2(0f, -1f * u), 1.6f * u, new ColorRgba(244, 240, 255, 255), 8);
                    batch.FillCircle(root + new Vector2(-4f * u, 0f), 2.6f * u, new ColorRgba(198, 146, 85, 255), 10);
                    batch.FillCircle(root + new Vector2(4f * u, 0.5f * u), 2.2f * u, new ColorRgba(214, 164, 100, 255), 10);
                }

                break;
            case CropKind.Tomato:
                batch.DrawLine(root, root + new Vector2(0f, -height - (3f * u)), new ColorRgba(150, 110, 70, 255), 1f * u);
                Bush(batch, top, root, u, stage, s_leaf);
                if (stage >= 2)
                {
                    ColorRgba fruit = stage == 3 ? new ColorRgba(228, 52, 44, 255) : new ColorRgba(150, 190, 70, 255);
                    batch.FillCircle(top + new Vector2(-3f * u, 3f * u), 2.2f * u, fruit, 10);
                    batch.FillCircle(top + new Vector2(3f * u, 1f * u), 2.2f * u, fruit, 10);
                }

                break;
            case CropKind.Pumpkin:
                batch.DrawLine(root + new Vector2(-6f * u, 0f), root + new Vector2(6f * u, -1f * u), s_stem, 1.4f * u);
                batch.FillCircle(root + new Vector2(-4f * u, -3f * u), (stage + 1) * 0.9f * u, s_leaf, 8);
                batch.FillCircle(root + new Vector2(4f * u, -4f * u), (stage + 1) * 0.8f * u, s_stem, 8);
                if (stage >= 2)
                {
                    float r = (stage == 3 ? 4.6f : 2.6f) * u;
                    batch.FillCircle(root, r + (0.9f * u), s_outline, 14);
                    batch.FillCircle(root, r, stage == 3 ? new ColorRgba(236, 112, 26, 255) : new ColorRgba(120, 168, 60, 255), 14);
                    batch.DrawLine(root + new Vector2(0f, -r), root + new Vector2(1.5f * u, -r - (2f * u)), s_stem, 1.4f * u);
                }

                break;
            case CropKind.Moonflower:
                batch.DrawLine(root, top, s_stem, 1.3f * u);
                batch.FillCircle(root + new Vector2(-2.5f * u, -3f * u), 1.8f * u, s_leaf, 8);
                if (stage == 3)
                {
                    batch.FillCircle(top, 5.5f * u, new ColorRgba(160, 180, 255, 70), 14);
                    for (int i = 0; i < 5; i++)
                    {
                        (float sin, float cos) = MathF.SinCos(i * MathF.Tau / 5f);
                        batch.FillCircle(top + (new Vector2(cos, sin) * 2.8f * u), 1.9f * u, new ColorRgba(199, 210, 254, 255), 8);
                    }

                    batch.FillCircle(top, 1.7f * u, new ColorRgba(253, 230, 138, 255), 8);
                }
                else if (stage == 2)
                {
                    batch.FillCircle(top, 2.2f * u, new ColorRgba(129, 140, 248, 255), 8);
                }

                break;
            case CropKind.None:
            default:
                break;
        }
    }

    private static void Bush(GeometryBatch batch, Vector2 top, Vector2 root, float u, int stage, ColorRgba leaf)
    {
        float r = (1.6f + (stage * 0.7f)) * u;
        batch.DrawLine(root, top, s_stem, 1.2f * u);
        batch.FillCircle(Vector2.Lerp(root, top, 0.45f) + new Vector2(-r, 0f), r, leaf, 10);
        batch.FillCircle(Vector2.Lerp(root, top, 0.55f) + new Vector2(r, 0f), r, leaf, 10);
        batch.FillCircle(top, r, leaf, 10);
    }
}
