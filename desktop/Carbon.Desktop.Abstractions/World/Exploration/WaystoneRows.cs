// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;

namespace Carbon.Desktop.Abstractions.World.Exploration;

/// <summary>Order, distance and bearing of waystone destinations (ADR-126).</summary>
public static class WaystoneRows
{
    /// <summary>
    /// Sorts by world, the one the traveller is in first and the others by id, then by distance from the waystone used.
    /// </summary>
    public static void Sort(WaystoneDestinationView[] entries, string currentWorldId, int fromTileX, int fromTileY)
    {
        ArgumentNullException.ThrowIfNull(entries);
        Array.Sort(entries, (a, b) =>
        {
            bool aHere = string.Equals(a.WorldId, currentWorldId, StringComparison.OrdinalIgnoreCase);
            bool bHere = string.Equals(b.WorldId, currentWorldId, StringComparison.OrdinalIgnoreCase);
            if (aHere != bHere)
            {
                return aHere ? -1 : 1;
            }

            int world = string.Compare(a.WorldId, b.WorldId, StringComparison.OrdinalIgnoreCase);
            if (world != 0)
            {
                return world;
            }

            int distance = DistanceTiles(fromTileX, fromTileY, a.TileX, a.TileY)
                .CompareTo(DistanceTiles(fromTileX, fromTileY, b.TileX, b.TileY));
            return distance != 0 ? distance : a.Id.CompareTo(b.Id);
        });
    }

    /// <summary>Gets the straight-line distance in whole tiles.</summary>
    public static int DistanceTiles(int fromTileX, int fromTileY, int toTileX, int toTileY)
    {
        double dx = (double)toTileX - fromTileX;
        double dy = (double)toTileY - fromTileY;
        return (int)Math.Round(Math.Sqrt((dx * dx) + (dy * dy)));
    }

    /// <summary>
    /// Gets the compass bearing as 0..7 = N, NE, E, SE, S, SW, W, NW, where north is towards smaller tile Y; -1 when the
    /// two tiles are the same.
    /// </summary>
    public static int Bearing(int fromTileX, int fromTileY, int toTileX, int toTileY)
    {
        if (fromTileX == toTileX && fromTileY == toTileY)
        {
            return -1;
        }

        double angle = Math.Atan2((double)toTileX - fromTileX, (double)fromTileY - toTileY);
        return ((int)Math.Round(angle / (Math.PI / 4.0)) + 8) % 8;
    }
}
