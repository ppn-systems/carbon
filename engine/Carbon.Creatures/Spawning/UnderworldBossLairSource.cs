// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Numerics;
using Carbon.Maps.Data;
using Carbon.Maps.Streaming;
using Carbon.Maps.Underworld;

namespace Carbon.Creatures.Spawning;

/// <summary>
/// The lairs of the keeper of the Root Fire (ADR-227 D10), as <see cref="UnderworldLairs"/> tells them. A lair is worked out
/// on the background workers of the world and is not known before, so the tick searches for none. Where players built over
/// it the keeper waits until the ground is free.
/// </summary>
public sealed class UnderworldBossLairSource : ILairSource
{
    private const int MaxCells = 256;

    // A fire this near the middle of the lair keeps the keeper from rising, as one does near a lair above.
    private const int CampfireClearTiles = 13;

    private readonly ChunkWorld2D _world;
    private readonly CellsAhead<Lair> _lairs;

    /// <summary>Initializes a new instance of the <see cref="UnderworldBossLairSource"/> class.</summary>
    /// <param name="world">The underworld's chunked world.</param>
    /// <param name="lairs">Where its lairs are.</param>
    public UnderworldBossLairSource(ChunkWorld2D world, UnderworldLairs lairs)
    {
        ArgumentNullException.ThrowIfNull(world);
        ArgumentNullException.ThrowIfNull(lairs);
        _world = world;
        _lairs = new CellsAhead<Lair>(world, MaxCells, (x, y) => lairs.TryGet(x, y, out (int X, int Y) tile) ? new Lair(true, tile.X, tile.Y) : default);
    }

    /// <inheritdoc/>
    public float CellSize => UnderworldLairs.CellTiles * _world.TileSize;

    /// <inheritdoc/>
    public float ChunkSize => Chunk2D.Size * _world.TileSize;

    /// <inheritdoc/>
    public bool IsKnown(int cellX, int cellY) => _lairs.TryGetFinished(cellX, cellY, out _);

    /// <inheritdoc/>
    public void Prepare(int cellX, int cellY) => _lairs.Prepare(cellX, cellY);

    /// <inheritdoc/>
    public bool TryGetLair(int cellX, int cellY, out Vector2 anchor)
    {
        anchor = default;
        // A known cell is read as it is: asking through Get would make a closure each time.
        Lair lair = _lairs.TryGetFinished(cellX, cellY, out Lair known) ? known : _lairs.Get(cellX, cellY);
        if (!lair.Exists || this.IsBuiltOn(lair.TileX, lair.TileY))
        {
            return false;
        }

        anchor = TileSpace.Middle(lair.TileX, lair.TileY, _world.TileSize);
        return true;
    }

    private bool IsBuiltOn(int tileX, int tileY) =>
        _world.Buildings.TryGetStructure(tileX, tileY, out _) ||
        _world.Buildings.Roofs.IsRoofedAt(tileX, tileY) ||
        _world.Buildings.FiresAndTraps.IsNearCampfire(tileX, tileY, CampfireClearTiles);

    private readonly record struct Lair(bool Exists, int TileX, int TileY);
}
