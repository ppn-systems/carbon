// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using Carbon.Maps.Caverns;
using Carbon.Maps.Data;
using Carbon.Maps.Landmarks;
using Carbon.Primitives.Hashing;
using Carbon.Primitives.Math;

namespace Carbon.Maps.Underworld;

/// <summary>
/// Where the keeper of the Root Fire lairs (ADR-227 D10): a function of the seed and the lair cell, the same for whoever
/// asks, from any thread. A lair cell holds at most one lair: the hub of a cave cell without a mine, so that ways lead to it
/// and its landing is level, dry and empty, whose neighbours' shafts all stand at least <see cref="AscentClearTiles"/> off.
/// Any land may hold one. A lair cell nobody has asked for may cost the plan of a few mines; a known one is read without
/// allocating.
/// </summary>
public sealed class UnderworldLairs
{
    /// <summary>Edge of a lair cell in cave cells.</summary>
    public const int CellSpan = 4;

    /// <summary>Edge of a lair cell in tiles.</summary>
    public const int CellTiles = CellSpan * CaveEntranceResolver.CellSize;

    /// <summary>How far every ascent stands from a lair at the least, in tiles.</summary>
    public const int AscentClearTiles = 224;

    private const int MaxCachedCells = 1024;
    private const ulong Salt = 0x7E3B9C15A6D4F208UL;

    // No shaft lies farther from its mine's entrance: the corner of the pocket, rounded up.
    private const int ShaftReach = (CavernPocketPlan.HalfExtent * 3 / 2) + 1;

    private readonly ulong _seed;
    private readonly CaveEntranceResolver _caves;
    private readonly DeepShaftResolver _shafts;
    private readonly UnderworldCellResolver _cells;
    private readonly SiteCache<Lair> _lairs = new(MaxCachedCells);

    internal UnderworldLairs(ulong seed, CaveEntranceResolver caves, DeepShaftResolver shafts, UnderworldCellResolver cells)
    {
        _seed = seed ^ Salt;
        _caves = caves ?? throw new ArgumentNullException(nameof(caves));
        _shafts = shafts ?? throw new ArgumentNullException(nameof(shafts));
        _cells = cells ?? throw new ArgumentNullException(nameof(cells));
    }

    /// <summary>Gets the lair cell a tile lies in.</summary>
    public static (int CellX, int CellY) CellOfTile(int tileX, int tileY) =>
        (DeterministicMath.FloorDiv(tileX, CellTiles), DeterministicMath.FloorDiv(tileY, CellTiles));

    /// <summary>Gets the tile at the middle of the lair of a lair cell.</summary>
    /// <returns><see langword="false"/> for a lair cell without a lair.</returns>
    public bool TryGet(int cellX, int cellY, out (int TileX, int TileY) tile)
    {
        Lair lair = _lairs.TryGet(cellX, cellY, out Lair cached) ? cached : this.Compute(cellX, cellY);
        tile = (lair.TileX, lair.TileY);
        return lair.Exists;
    }

    // Apart from TryGet so that its closure is allocated only on a miss.
    private Lair Compute(int cellX, int cellY) => _lairs.GetOrCompute(cellX, cellY, () => this.Find(cellX, cellY));

    // The cave cells of the lair cell are tried in an order the seed draws; the first that will do holds the lair.
    private Lair Find(int cellX, int cellY)
    {
        const int Count = CellSpan * CellSpan;
        Span<ulong> order = stackalloc ulong[Count];
        for (int i = 0; i < Count; i++)
        {
            // The low four bits name the cave cell, so no two keys are alike.
            order[i] = (SpatialHash.Hash(_seed, (cellX * CellSpan) + (i % CellSpan), (cellY * CellSpan) + (i / CellSpan)) << 4) | (uint)i;
        }

        order.Sort();
        foreach (ulong key in order)
        {
            int i = (int)(key & (Count - 1));
            int x = (cellX * CellSpan) + (i % CellSpan);
            int y = (cellY * CellSpan) + (i / CellSpan);
            if (_caves.GetCell(x, y).Exists)
            {
                continue;
            }

            UnderworldCell cell = _cells.GetCell(x, y);
            if (this.IsFarFromAscents(x, y, cell.HubX, cell.HubY))
            {
                return new Lair(true, cell.HubX, cell.HubY);
            }
        }

        return default;
    }

    // The cells round the hub's own are all that can hold a shaft this near. A mine is planned only where its entrance does
    // not settle the question.
    private bool IsFarFromAscents(int caveX, int caveY, int tileX, int tileY)
    {
        for (int dy = -1; dy <= 1; dy++)
        {
            for (int dx = -1; dx <= 1; dx++)
            {
                CaveEntranceSite site = _caves.GetCell(caveX + dx, caveY + dy);
                if (!site.Exists || IsAtLeast(site.TileX - tileX, site.TileY - tileY, AscentClearTiles + ShaftReach))
                {
                    continue;
                }

                if (!IsAtLeast(site.TileX - tileX, site.TileY - tileY, AscentClearTiles - ShaftReach))
                {
                    return false;
                }

                DeepShaftSite shaft = _shafts.GetCell(caveX + dx, caveY + dy);
                if (shaft.Exists && !IsAtLeast(shaft.TileX - tileX, shaft.TileY - tileY, AscentClearTiles))
                {
                    return false;
                }
            }
        }

        return true;
    }

    private static bool IsAtLeast(int dx, int dy, int tiles) => ((long)dx * dx) + ((long)dy * dy) >= (long)tiles * tiles;

    private readonly record struct Lair(bool Exists, int TileX, int TileY);
}
