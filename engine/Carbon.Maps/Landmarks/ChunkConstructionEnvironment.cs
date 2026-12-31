// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using Carbon.Maps.Building.Construction;
using Carbon.Maps.Data;
using Carbon.Maps.Landmarks.Balloons;
using Carbon.Maps.Landmarks.Outposts;
using Carbon.Maps.Streaming;

namespace Carbon.Maps.Landmarks;

/// <summary>
/// <see cref="IConstructionEnvironment"/> backed by a <see cref="ChunkWorld2D"/>. Terrain reads use
/// <see cref="TileGround.PeekTile"/> so validation never generates chunks.
/// </summary>
public sealed class ChunkConstructionEnvironment : IConstructionEnvironment
{
    private readonly ChunkWorld2D _world;
    private readonly Func<int, int, bool>? _isEntityAt;

    /// <summary>Initializes a new instance of the <see cref="ChunkConstructionEnvironment"/> class.</summary>
    /// <param name="world">The chunk world.</param>
    /// <param name="isEntityAt">Optional predicate reporting live entities on a tile; none are reported when omitted.</param>
    public ChunkConstructionEnvironment(ChunkWorld2D world, Func<int, int, bool>? isEntityAt = null)
    {
        _world = world ?? throw new ArgumentNullException(nameof(world));
        _isEntityAt = isEntityAt;
    }

    /// <inheritdoc/>
    public bool HasFallen(int worldTileX, int worldTileY) => _world.HasFallen(worldTileX, worldTileY);

    /// <inheritdoc/>
    public MapTile GetTerrain(int worldTileX, int worldTileY) => _world.Ground.PeekTile(worldTileX, worldTileY);

    /// <inheritdoc/>
    /// <remarks>
    /// Any active natural prop (including non-solid bushes, stones, branches, stumps, or saplings)
    /// blocks construction until cleared.
    /// </remarks>
    public bool HasSolidProp(int worldTileX, int worldTileY) =>
        _world.Props.HasActivePropAt(worldTileX, worldTileY);

    /// <inheritdoc/>
    public bool IsKeptClear(int worldTileX, int worldTileY) =>
        (_world.Generator is IWildBalloonSites { Balloons: { } balloons } && balloons.IsCampGround(worldTileX, worldTileY)) ||
        (_world.Generator is IOutpostSites { Outposts: { } outposts } && outposts.IsHeldGround(worldTileX, worldTileY, _world));

    /// <inheritdoc/>
    public bool IsOccupiedByEntity(int worldTileX, int worldTileY) => _isEntityAt?.Invoke(worldTileX, worldTileY) ?? false;
}
