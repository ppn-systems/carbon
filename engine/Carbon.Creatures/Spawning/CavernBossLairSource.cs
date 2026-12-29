// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Numerics;
using Carbon.Maps.Caverns;
using Carbon.Maps.Data;

namespace Carbon.Creatures.Spawning;

/// <summary>
/// <see cref="ILairSource"/> over an <see cref="ICavernPocketSites"/> generator: anchors the cavern boss
/// at each pocket's <c>GrandHall</c> boss tile (ADR-077).
/// </summary>
public sealed class CavernBossLairSource : ILairSource
{
    private readonly ICavernPocketSites _sites;
    private readonly float _tileSize;

    /// <summary>Initializes a new instance of the <see cref="CavernBossLairSource"/> class.</summary>
    /// <param name="sites">Cavern pocket site provider.</param>
    /// <param name="tileSize">World units per tile (default 32).</param>
    public CavernBossLairSource(ICavernPocketSites sites, float tileSize = 32f)
    {
        ArgumentNullException.ThrowIfNull(sites);
        ArgumentOutOfRangeException.ThrowIfNegativeOrZero(tileSize);
        _sites = sites;
        _tileSize = tileSize;
    }

    /// <inheritdoc/>
    public float CellSize => _sites.PocketStride * _tileSize;

    /// <inheritdoc/>
    public float ChunkSize => Chunk2D.Size * _tileSize;

    /// <inheritdoc/>
    public bool TryGetLair(int cellX, int cellY, out Vector2 anchor)
    {
        if (_sites.TryGetPocketGrandHall(cellX, cellY, out (int TileX, int TileY) bossTile, out _))
        {
            anchor = new Vector2((bossTile.TileX + 0.5f) * _tileSize, (bossTile.TileY + 0.5f) * _tileSize);
            return true;
        }

        anchor = default;
        return false;
    }

    /// <inheritdoc/>
    public void Prepare(int cellX, int cellY)
    {
        // A pocket names its own boss tile; there is nothing to look for ahead.
    }
}
