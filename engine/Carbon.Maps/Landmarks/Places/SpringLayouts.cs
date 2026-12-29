// Copyright (c) 2026 PPN Systems. All rights reserved.

using System.Collections.Generic;
using Carbon.Contracts.Maps.Building;
using Carbon.Maps.Settlements;

namespace Carbon.Maps.Landmarks.Places;

/// <summary>
/// What a hot spring is built of (ADR-213 D1): the pool, one stone lantern beside it and one bench with its towel and
/// bucket. All three stand clear of one another, so one walks round each of them. The south side of the pool is open.
/// </summary>
internal static class SpringLayouts
{
    /// <summary>The column of the step into the pool, from the pool's left edge.</summary>
    public const int StepX = 3;

    /// <summary>The row below the pool, from the pool's top edge, where a visitor stands to enter.</summary>
    public const int StepY = 5;

    /// <summary>The farthest a piece reaches left or right of the step.</summary>
    public const int Reach = 7;

    /// <summary>The tiles kept clear of what grows, from the pool's top-left corner.</summary>
    public const int ClearLeft = -3;
    public const int ClearTop = -3;
    public const int ClearRight = SpringPool.Width + 2;
    public const int ClearBottom = SpringPool.Height + 1;

    private const int BenchWidth = 2;

    /// <summary>Appends the pieces of a spring whose pool's top-left corner is at the tile.</summary>
    public static void Expand(int left, int top, byte variant, List<VillagePlacement> output)
    {
        bool lanternEast = (variant & 1) != 0;
        bool benchAside = (variant & 2) != 0;
        Add(output, StructureKind.HotSpring, left, top, SpringPool.Width, SpringPool.Height);
        Add(output, StructureKind.SpringLantern, left + (lanternEast ? SpringPool.Width : -1), top + 1, 1, 1);

        // Behind the pool, or at the side across from the lantern: never before the open side.
        int benchX = benchAside
            ? left + (lanternEast ? -BenchWidth : SpringPool.Width)
            : left + (lanternEast ? 1 : SpringPool.Width - 1 - BenchWidth);
        Add(output, StructureKind.SpringBench, benchX, benchAside ? top + 3 : top - 1, BenchWidth, 1);
    }

    private static void Add(List<VillagePlacement> output, StructureKind type, int x, int y, int width, int height)
    {
        for (int dy = 0; dy < height; dy++)
        {
            for (int dx = 0; dx < width; dx++)
            {
                output.Add(new VillagePlacement(x + dx, y + dy, type, StructureRotation.North, x, y, StructureKind.None));
            }
        }
    }
}
