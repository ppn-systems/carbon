// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Numerics;
using Carbon.Maps.Building;
using Carbon.Maps.Building.Structures;
using Carbon.Maps.Streaming;

namespace Carbon.Application.World.FastTravel;

/// <summary>
/// Where a traveller to a bed or a waystone is put down: the nearest free tile beside it that no wall or door hides
/// (ADR-139). Call under the world lock.
/// </summary>
internal sealed class ArrivalSpot(ChunkWorld2D chunkWorld, float tileSize)
{
    /// <summary>The farthest a traveller is put down from the tile of the bed or waystone, on either axis.</summary>
    public const int SearchTiles = 3;

    // Nearest first; among equals the lower row, then the lower column, so the same place answers the same way.
    private static readonly (int X, int Y)[] s_offsets = BuildOffsets();

    /// <summary>Gets the middle of the free tile beside (<paramref name="tileX"/>, <paramref name="tileY"/>).</summary>
    public bool TryFind(int tileX, int tileY, out Vector2 position)
    {
        Vector2 from = CentreOf(tileX, tileY);
        foreach ((int dx, int dy) in s_offsets)
        {
            int x = tileX + dx;
            int y = tileY + dy;
            if (this.IsFree(x, y) && StationReach.CanReachTile(chunkWorld.Buildings, from, tileSize, x, y, SearchTiles))
            {
                position = CentreOf(x, y);
                return true;
            }
        }

        position = default;
        return false;

        Vector2 CentreOf(int x, int y) => new((x + 0.5f) * tileSize, (y + 0.5f) * tileSize);
    }

    /// <summary>
    /// Gets the middle of the tile when it is free and nothing hides it from (<paramref name="fromX"/>,
    /// <paramref name="fromY"/>).
    /// </summary>
    public bool TryStandOn(int fromX, int fromY, int tileX, int tileY, out Vector2 position)
    {
        Vector2 from = new((fromX + 0.5f) * tileSize, (fromY + 0.5f) * tileSize);
        position = new Vector2((tileX + 0.5f) * tileSize, (tileY + 0.5f) * tileSize);
        return this.IsFree(tileX, tileY) && StationReach.CanReachTile(chunkWorld.Buildings, from, tileSize, tileX, tileY, SearchTiles);
    }

    private bool IsFree(int tileX, int tileY)
    {
        // Loads the chunk, so that its props stand where the walkability grid looks for them.
        _ = chunkWorld.Chunks.LoadTile(tileX, tileY);
        return chunkWorld.NavGrid.IsWalkable(tileX, tileY) &&
            (!chunkWorld.Buildings.TryGetStructure(tileX, tileY, out StructureTile structure) || structure.Category != StructureCategory.Door);
    }

    private static (int X, int Y)[] BuildOffsets()
    {
        int side = (SearchTiles * 2) + 1;
        (int X, int Y)[] offsets = new (int, int)[(side * side) - 1];
        int count = 0;
        for (int y = -SearchTiles; y <= SearchTiles; y++)
        {
            for (int x = -SearchTiles; x <= SearchTiles; x++)
            {
                if (x != 0 || y != 0)
                {
                    offsets[count++] = (x, y);
                }
            }
        }

        Array.Sort(offsets, static (a, b) =>
        {
            int nearer = ((a.X * a.X) + (a.Y * a.Y)).CompareTo((b.X * b.X) + (b.Y * b.Y));
            return nearer != 0 ? nearer : a.Y != b.Y ? a.Y.CompareTo(b.Y) : a.X.CompareTo(b.X);
        });
        return offsets;
    }
}
