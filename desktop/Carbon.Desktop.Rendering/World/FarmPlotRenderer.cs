// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Diagnostics;
using System.Numerics;
using Carbon.Desktop.Abstractions.World.Exploration;
using Carbon.Desktop.Abstractions.World.Ports;
using Carbon.Desktop.Rendering.Camera;
using Carbon.Desktop.Rendering.Common.LightingAndWeather;
using Carbon.Desktop.Rendering.World.Farming;
using Carbon.Graphics.Batching.Common;
using Carbon.Graphics.Batching.Geometry;
using Carbon.Maps.Building.Structures;
using Carbon.Maps.Farming;
using Carbon.Maps.Streaming;

namespace Carbon.Desktop.Rendering.World;

/// <summary>
/// Finds the farm plots and sprinklers in view (ADR-103, ADR-125) and has the field drawn on the ground under everyone:
/// soil and wet, the crops row by row from north to south, then the spray. Allocation-free.
/// </summary>
internal static class FarmPlotRenderer
{
    /// <summary>Draws the plots whose tiles lie in view.</summary>
    public static void Draw(GeometryBatch batch, IWorldTerrainView terrain, ChunkWorld2D chunks, in ViewBounds view, float time, in WindField wind)
    {
        if (terrain.Farming.Plots is { } plots)
        {
            Draw(batch, plots, chunks, view.Rect, Stopwatch.GetElapsedTime(0).TotalSeconds, time, in wind);
        }
    }

    /// <summary>Draws the field of <paramref name="plots"/> as it looks at <paramref name="now"/> on the client clock.</summary>
    public static void Draw(GeometryBatch batch, FarmPlotStore plots, ChunkWorld2D chunks, in RectangleF view, double now, float time, in WindField wind)
    {
        float tile = chunks.TileSize;

        // Low has no least line width, and draws the field standing still.
        bool still = batch.MinLineThickness <= 0f;
        int firstX = (int)MathF.Floor(view.Left / tile);
        int firstY = (int)MathF.Floor(view.Top / tile);
        int lastX = (int)MathF.Floor(view.Right / tile);
        int lastY = (int)MathF.Floor(view.Bottom / tile);
        for (int y = firstY; y <= lastY; y++)
        {
            for (int x = firstX; x <= lastX; x++)
            {
                Vector2 origin = new(x * tile, y * tile);
                if (FieldGround.IsPlot(chunks.Buildings, x, y) && plots.TryGet(x, y, now, out FarmPlotView plot))
                {
                    FieldSoil.Draw(batch, in plot, FieldGround.SoilBeside(chunks.Buildings, x, y), origin, tile);
                    PlotCrops.Draw(batch, in plot, origin, tile, in wind, still);
                }
                else if (FieldGround.IsBed(chunks.Buildings, x, y))
                {
                    // Its furrows and wet are baked under the sprinkler (SprinklerBedBaker).
                    FieldSoil.DrawRim(batch, x, y, FieldGround.SoilBeside(chunks.Buildings, x, y), origin, tile);
                }
            }
        }

        for (int y = firstY; y <= lastY; y++)
        {
            for (int x = firstX; x <= lastX; x++)
            {
                if (chunks.Buildings.TryGetStructure(x, y, out StructureTile structure) && !structure.IsDestroyed &&
                    FarmingRules.IsSprinkler(structure.Type))
                {
                    Vector2 head = new((x + 0.5f) * tile, (y + 0.25f) * tile);
                    SprinklerSpray.Draw(batch, head, plots.Rules?.SprinklerRadiusOf(structure.Type) ?? 1, tile, time, still);
                }
            }
        }
    }
}
