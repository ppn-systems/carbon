// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Collections.Generic;
using Carbon.Contracts.Maps.Building.C2S;
using Carbon.Maps.Building.Structures;

namespace Carbon.Desktop.Abstractions.World.Construction;

/// <summary>
/// Computes tile anchor coordinates for single, line, hollow rectangle, and filled rectangle drag-to-build shapes,
/// capped at <see cref="MapStructurePlaceBatch.MaxTiles"/> so client previews match server batch limits.
/// </summary>
public static class BuildDragPlanner
{
    /// <summary>Default drag mode for a structure category (draw-style category mapping).</summary>
    public static BuildDrawMode DefaultDrawModeFor(StructureCategory category) => category switch
    {
        StructureCategory.Wall => BuildDrawMode.Line,
        StructureCategory.Floor => BuildDrawMode.FilledRectangle,
        StructureCategory.Door
            or StructureCategory.Pillar
            or StructureCategory.Station
            or StructureCategory.Furniture
            or StructureCategory.None
            or _ => BuildDrawMode.SingleTile,
    };

    /// <summary>
    /// Fills <paramref name="destination"/> with unique tile coordinates for <paramref name="mode"/> from
    /// (<paramref name="startX"/>, <paramref name="startY"/>) to (<paramref name="endX"/>, <paramref name="endY"/>),
    /// capped at <see cref="MapStructurePlaceBatch.MaxTiles"/>.
    /// </summary>
    public static void CollectTiles(
        BuildDrawMode mode,
        int startX,
        int startY,
        int endX,
        int endY,
        List<(int X, int Y)> destination,
        int maxTiles = MapStructurePlaceBatch.MaxTiles)
    {
        ArgumentNullException.ThrowIfNull(destination);
        destination.Clear();
        int cap = Math.Clamp(maxTiles, 1, MapStructurePlaceBatch.MaxTiles);

        switch (mode)
        {
            case BuildDrawMode.SingleTile:
                destination.Add((endX, endY));
                break;

            case BuildDrawMode.Line:
                CollectLine(startX, startY, endX, endY, destination, cap);
                break;

            case BuildDrawMode.EmptyRectangle:
                CollectEmptyRectangle(startX, startY, endX, endY, destination, cap);
                break;

            case BuildDrawMode.FilledRectangle:
                CollectFilledRectangle(startX, startY, endX, endY, destination, cap);
                break;

            default:
                destination.Add((endX, endY));
                break;
        }
    }

    private static void CollectLine(int x0, int y0, int x1, int y1, List<(int X, int Y)> destination, int cap)
    {
        int dx = Math.Abs(x1 - x0);
        int dy = Math.Abs(y1 - y0);
        int sx = x0 < x1 ? 1 : -1;
        int sy = y0 < y1 ? 1 : -1;
        int err = dx - dy;

        while (destination.Count < cap)
        {
            destination.Add((x0, y0));
            if (x0 == x1 && y0 == y1)
            {
                break;
            }

            int e2 = err * 2;
            if (e2 > -dy)
            {
                err -= dy;
                x0 += sx;
            }

            if (e2 < dx)
            {
                err += dx;
                y0 += sy;
            }
        }
    }

    private static void CollectEmptyRectangle(int x0, int y0, int x1, int y1, List<(int X, int Y)> destination, int cap)
    {
        int minX = Math.Min(x0, x1);
        int maxX = Math.Max(x0, x1);
        int minY = Math.Min(y0, y1);
        int maxY = Math.Max(y0, y1);

        for (int x = minX; x <= maxX && destination.Count < cap; x++)
        {
            destination.Add((x, minY));
        }

        if (maxY > minY)
        {
            for (int y = minY + 1; y < maxY && destination.Count < cap; y++)
            {
                destination.Add((maxX, y));
            }

            for (int x = maxX; x >= minX && destination.Count < cap; x--)
            {
                destination.Add((x, maxY));
            }

            if (maxX > minX)
            {
                for (int y = maxY - 1; y > minY && destination.Count < cap; y--)
                {
                    destination.Add((minX, y));
                }
            }
        }
    }

    private static void CollectFilledRectangle(int x0, int y0, int x1, int y1, List<(int X, int Y)> destination, int cap)
    {
        int minX = Math.Min(x0, x1);
        int maxX = Math.Max(x0, x1);
        int minY = Math.Min(y0, y1);
        int maxY = Math.Max(y0, y1);

        for (int y = minY; y <= maxY && destination.Count < cap; y++)
        {
            for (int x = minX; x <= maxX && destination.Count < cap; x++)
            {
                destination.Add((x, y));
            }
        }
    }
}
