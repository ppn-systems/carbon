// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Numerics;
using Carbon.Maps.Data;
using Carbon.Maps.Landmarks;
using Carbon.Primitives.Hashing;
using Carbon.Primitives.Random;

namespace Carbon.Maps.Underworld;

/// <summary>
/// Lays the hub and the ways of each cell of the underworld: a function of the seed, the cell and its mine's shaft, and of
/// no neighbour. A cached cell is read without allocating.
/// </summary>
internal sealed class UnderworldCellResolver
{
    private const int Size = CaveEntranceResolver.CellSize;
    private const int MaxCachedCells = 1024;

    // A way's control points keep this far inside the cell, more than half the width of a way.
    private const float Inside = 8f;

    // How far a way runs straight out of a gate before it may turn: what keeps it whole across the border.
    private const float GateRun = 56f;
    private const int MinBend = 16;
    private const int MaxBend = 64;
    private const ulong HubSalt = 0x4C8F2A7E1D953B06UL;
    private const ulong BendSalt = 0xA13D6E5B9F07C248UL;

    private readonly ulong _seed;
    private readonly DeepShaftResolver _shafts;
    private readonly SiteCache<UnderworldCell> _cells = new(MaxCachedCells);

    public UnderworldCellResolver(ulong seed, DeepShaftResolver shafts)
    {
        _seed = seed;
        _shafts = shafts ?? throw new ArgumentNullException(nameof(shafts));
    }

    public UnderworldCell GetCell(int cellX, int cellY) =>
        _cells.TryGet(cellX, cellY, out UnderworldCell cached) ? cached : this.Compute(cellX, cellY);

    /// <summary>Whether a cell is known or being made, which costs no allocation.</summary>
    public bool HasCell(int cellX, int cellY) => _cells.Contains(cellX, cellY);

    // Apart from GetCell so that its closure is allocated only on a miss.
    private UnderworldCell Compute(int cellX, int cellY) => _cells.GetOrCompute(cellX, cellY, () => this.Lay(cellX, cellY));

    private UnderworldCell Lay(int cellX, int cellY)
    {
        DeepShaftSite shaft = _shafts.GetCell(cellX, cellY);
        (int x, int y) = shaft.Exists ? (shaft.TileX, shaft.TileY) : this.HashedHub(cellX, cellY);
        Vector2 hub = new(x + 0.5f, y + 0.5f);
        DeterministicRandom rng = new(SpatialHash.Hash(_seed ^ BendSalt, cellX, cellY));
        Vector2 low = new((cellX * Size) + Inside, (cellY * Size) + Inside);
        Vector2 high = new(((cellX + 1) * Size) - Inside, ((cellY + 1) * Size) - Inside);
        UnderworldWay[] ways =
        [
            To(hub, UnderworldGate.West(_seed, cellX, cellY), Vector2.UnitX, low, high, ref rng),
            To(hub, UnderworldGate.West(_seed, cellX + 1, cellY), -Vector2.UnitX, low, high, ref rng),
            To(hub, UnderworldGate.North(_seed, cellX, cellY), Vector2.UnitY, low, high, ref rng),
            To(hub, UnderworldGate.North(_seed, cellX, cellY + 1), -Vector2.UnitY, low, high, ref rng),
        ];
        return new UnderworldCell(shaft.Exists, x, y, ways);
    }

    // Where a mine would have had room for its entrance.
    private (int X, int Y) HashedHub(int cellX, int cellY)
    {
        const int Margin = CaveEntranceResolver.CellMargin;
        const int Span = Size - (2 * Margin);
        ulong hash = SpatialHash.Hash(_seed ^ HubSalt, cellX, cellY);
        return ((cellX * Size) + Margin + (int)(hash % Span), (cellY * Size) + Margin + (int)((hash >> 24) % Span));
    }

    private static UnderworldWay To(
        Vector2 hub, Vector2 gate, Vector2 inward, Vector2 low, Vector2 high, ref DeterministicRandom rng)
    {
        Vector2 straight = gate - hub;
        Vector2 across = new Vector2(-straight.Y, straight.X) / MathF.Max(1f, straight.Length());
        float bend = rng.NextInt(MinBend, MaxBend) * (rng.NextInt(0, 2) == 0 ? -1f : 1f);
        Vector2 first = Vector2.Clamp(hub + (straight * 0.4f) + (across * bend), low, high);
        return new UnderworldWay(hub, first, gate + (inward * GateRun), gate);
    }
}
