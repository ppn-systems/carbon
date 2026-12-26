// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Collections.Generic;

namespace Carbon.Maps.Travel;

/// <summary>
/// The tiles beside a balloon's dock a traveller may be put down on (ADR-187 D8): never the dock itself, on the side of
/// the town first, nearest first.
/// </summary>
public static class DockArrivalTiles
{
    /// <summary>The farthest tile from the dock, on either axis.</summary>
    public const int Reach = 2;

    /// <summary>Gets the candidates around <paramref name="dock"/>; the town lies to the north of it.</summary>
    public static (int X, int Y)[] Around((int X, int Y) dock)
    {
        List<(int X, int Y)> offsets = [];
        for (int y = -Reach; y <= Reach; y++)
        {
            for (int x = -Reach; x <= Reach; x++)
            {
                if (x != 0 || y != 0)
                {
                    offsets.Add((x, y));
                }
            }
        }

        offsets.Sort(static (a, b) =>
        {
            int side = Side(a.Y).CompareTo(Side(b.Y));
            if (side != 0)
            {
                return side;
            }

            int near = ((a.X * a.X) + (a.Y * a.Y)).CompareTo((b.X * b.X) + (b.Y * b.Y));
            return near != 0 ? near : a.Y != b.Y ? a.Y.CompareTo(b.Y) : a.X.CompareTo(b.X);
        });

        (int X, int Y)[] tiles = new (int, int)[offsets.Count];
        for (int i = 0; i < tiles.Length; i++)
        {
            tiles[i] = (dock.X + offsets[i].X, dock.Y + offsets[i].Y);
        }

        return tiles;

        // Toward the town, then beside the dock, then behind it.
        static int Side(int dy) => Math.Sign(dy);
    }
}
