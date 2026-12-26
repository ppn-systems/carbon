// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Collections.Generic;
using Carbon.Desktop.Hud.Minimap.Pins;
using Carbon.Maps.Data;

namespace Carbon.Desktop.Hud.Minimap.Land;

/// <summary>
/// A place that is marked and named keeps painted ground under its sign: within <see cref="Radius"/> tiles of it the edge
/// eats at most <see cref="Allowed"/> tiles, and further out it gets its depth back a tile per tile.
/// </summary>
internal static class PlaceClearance
{
    public const int Radius = 10;
    public const int Allowed = 4;

    /// <summary>How far from a place the edge can still be held back.</summary>
    public const int Range = Radius + EdgeWave.MaxDepth - (Allowed - 2);

    /// <summary>
    /// Gathers into <paramref name="near"/> the places that hold the edge of chunk <c>(chunkX, chunkY)</c> and returns how
    /// many; a full buffer drops the rest.
    /// </summary>
    public static int Gather(IReadOnlyList<MapLandmark> places, int chunkX, int chunkY, Span<MapLandmark> near)
    {
        int minX = (chunkX * Chunk2D.Size) - Range;
        int minY = (chunkY * Chunk2D.Size) - Range;
        int span = Chunk2D.Size + (2 * Range);
        int count = 0;
        for (int i = 0; i < places.Count && count < near.Length; i++)
        {
            MapLandmark place = places[i];
            if ((uint)(place.TileX - minX) < span && (uint)(place.TileY - minY) < span)
            {
                near[count++] = place;
            }
        }

        return count;
    }

    /// <summary>
    /// Gets the depth the edge may have at world tile <c>(x, y)</c> where the wave alone would eat
    /// <paramref name="depth"/>. Near a place the teeth of the wave stay, so the held edge is not a straight line.
    /// </summary>
    public static int Limit(int depth, int x, int y, ReadOnlySpan<MapLandmark> places)
    {
        for (int i = 0; i < places.Length; i++)
        {
            float dx = places[i].TileX - x;
            float dy = places[i].TileY - y;
            float beyond = MathF.Max(0f, MathF.Sqrt((dx * dx) + (dy * dy)) - Radius);
            // The held depth is odd or even as the wave's is, so the steps between blocks of teeth stay.
            int held = Allowed - 2 + (depth % 3) + (int)beyond;
            depth = Math.Min(depth, held - ((held ^ depth) & 1));
        }

        return depth;
    }

    /// <summary>Gets whether world tile <c>(x, y)</c> is within the clearance of a place, where no corner is rounded off.</summary>
    public static bool Holds(int x, int y, ReadOnlySpan<MapLandmark> places)
    {
        for (int i = 0; i < places.Length; i++)
        {
            float dx = places[i].TileX - x;
            float dy = places[i].TileY - y;
            if ((dx * dx) + (dy * dy) <= Radius * Radius)
            {
                return true;
            }
        }

        return false;
    }
}
