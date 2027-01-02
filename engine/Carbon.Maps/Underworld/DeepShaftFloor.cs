// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using Carbon.Maps.Caverns;

namespace Carbon.Maps.Underworld;

/// <summary>
/// The floor of a mine as one walks it from the ladder to the shaft: open, on the level of the ladder, since a terrace takes
/// a jump, and clear of the chest, the caches and the motherlode, which no one can clear away. Tiles are counted from the
/// pocket's corner.
/// </summary>
internal sealed class DeepShaftFloor
{
    public const int Grid = CavernPocketPlan.GridSize;

    /// <summary>The tile one stands on when one has come down the ladder.</summary>
    public const int Ladder = ((CavernPocketPlan.HalfExtent + 1) * Grid) + CavernPocketPlan.HalfExtent;

    private readonly bool[] _open = new bool[CavernPocketPlan.TileCount];

    private DeepShaftFloor()
    {
    }

    public bool IsOpen(int x, int y) => (uint)x < Grid && (uint)y < Grid && _open[(y * Grid) + x];

    public static DeepShaftFloor From(CavernFloor floor, in CaveEntranceSite site, in CavernReservedSpots reserved)
    {
        DeepShaftFloor walked = new();
        byte level = floor.HeightAt(Ladder % Grid, Ladder / Grid);
        for (int y = 0; y < Grid; y++)
        {
            for (int x = 0; x < Grid; x++)
            {
                walked._open[(y * Grid) + x] = floor.IsWalkable(x, y) && floor.HeightAt(x, y) == level;
            }
        }

        if (reserved.Hall is GrandHallSites hall)
        {
            walked.Close(Local(in site, hall.ChestTile), 0);
        }

        foreach ((int X, int Y) cache in reserved.Caches)
        {
            walked.Close(cache, 0);
        }

        if (reserved.Motherlode is { } mass)
        {
            walked.Close(mass, 1);
        }

        return walked;
    }

    /// <summary>Turns a world tile into a tile of the pocket.</summary>
    public static (int X, int Y) Local(in CaveEntranceSite site, (int TileX, int TileY) tile) =>
        (tile.TileX - site.TileX + CavernPocketPlan.HalfExtent, tile.TileY - site.TileY + CavernPocketPlan.HalfExtent);

    private void Close((int X, int Y) middle, int around)
    {
        for (int y = Math.Max(0, middle.Y - around); y <= Math.Min(Grid - 1, middle.Y + around); y++)
        {
            for (int x = Math.Max(0, middle.X - around); x <= Math.Min(Grid - 1, middle.X + around); x++)
            {
                _open[(y * Grid) + x] = false;
            }
        }
    }
}
