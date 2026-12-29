// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Numerics;
using Carbon.Maps.Data;
using Carbon.Maps.Hydrology;
using Carbon.Maps.Streaming;

namespace Carbon.Creatures.Spawning;

/// <summary><see cref="ILairSource"/> over a procedural <see cref="ChunkWorld2D"/>: the <see cref="AbyssLairs"/> of its seed.</summary>
public sealed class ChunkWorldLairSource : ILairSource
{
    private const int MaxCells = 1024;

    private readonly CellsAhead<(bool Exists, int X, int Y)> _lairs;
    private readonly float _tileSize;

    /// <summary>Initializes a new instance of the <see cref="ChunkWorldLairSource"/> class.</summary>
    /// <param name="world">The world.</param>
    /// <param name="lairChance">Chance that a lair cell with open abyss holds a lair.</param>
    public ChunkWorldLairSource(ChunkWorld2D world, float lairChance)
    {
        ArgumentNullException.ThrowIfNull(world);
        AbyssLairs lairs = new(world.Generator, world.Generator.Seed, lairChance);
        _lairs = new CellsAhead<(bool Exists, int X, int Y)>(
            world,
            MaxCells,
            (cellX, cellY) => (lairs.TryGetLair(cellX, cellY, out (int X, int Y) anchor), anchor.X, anchor.Y));
        _tileSize = world.TileSize;
    }

    /// <inheritdoc/>
    public float CellSize => AbyssLairs.CellTiles * _tileSize;

    /// <inheritdoc/>
    public float ChunkSize => Chunk2D.Size * _tileSize;

    /// <inheritdoc/>
    public bool TryGetLair(int cellX, int cellY, out Vector2 anchor)
    {
        (bool exists, int x, int y) = _lairs.Get(cellX, cellY);
        anchor = exists ? new Vector2((x + 0.5f) * _tileSize, (y + 0.5f) * _tileSize) : default;
        return exists;
    }

    /// <inheritdoc/>
    public void Prepare(int cellX, int cellY) => _lairs.Prepare(cellX, cellY);
}
