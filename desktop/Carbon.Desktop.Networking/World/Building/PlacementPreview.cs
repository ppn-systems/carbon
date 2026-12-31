// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Collections.Generic;
using System.Numerics;
using Carbon.Contracts.Entities.Presence;
using Carbon.Contracts.Maps.Building;
using Carbon.Desktop.Abstractions.World.Views;
using Carbon.Maps.Building;
using Carbon.Maps.Building.Placement;
using Carbon.Maps.Building.Structures;
using Carbon.Maps.Landmarks;
using Carbon.Maps.Streaming;

namespace Carbon.Desktop.Networking.World.Building;

/// <summary>
/// Placement previews run with the same <see cref="PlacementRule"/> the server uses. Runs under the world lock.
/// </summary>
internal sealed class PlacementPreview
{
    private readonly BuildPermissionTable _permissions = new();
    private PlacementRule? _rule;
    private ChunkWorld2D? _world;
    private StructureCatalog? _catalog;
    private IReadOnlyList<RemoteEntityView> _remotes = [];
    private float _tileSize = 32f;
    private int _localTileX = int.MinValue;
    private int _localTileY = int.MinValue;

    /// <summary>Forgets the rule and what it was read in: the world is left.</summary>
    public void ForgetLocked()
    {
        _rule = null;
        _world = null;
        _remotes = [];
    }

    /// <summary>
    /// Validates a placement against <paramref name="world"/>, treating the local player's tile and every remote
    /// entity's tile (except loot and projectiles) as occupied.
    /// </summary>
    public BuildOutcomeCode PreviewLocked(
        ChunkWorld2D world,
        StructureCatalog catalog,
        IReadOnlyList<RemoteEntityView> remotes,
        Vector2 localPosition,
        float tileSize,
        int tileX,
        int tileY,
        StructureKind type,
        StructureRotation rotation)
    {
        if (!ReferenceEquals(_world, world) || !ReferenceEquals(_catalog, catalog) || _rule is null)
        {
            _world = world;
            _catalog = catalog;
            _rule = WorldConstruction.Rule(world, catalog, _permissions, this.IsEntityOnTile);
        }

        _remotes = remotes;
        _tileSize = tileSize;
        _localTileX = (int)MathF.Floor(localPosition.X / tileSize);
        _localTileY = (int)MathF.Floor(localPosition.Y / tileSize);
        return _rule.Validate(tileX, tileY, type, rotation);
    }

    private bool IsEntityOnTile(int tileX, int tileY)
    {
        if (tileX == _localTileX && tileY == _localTileY)
        {
            return true;
        }

        for (int i = 0; i < _remotes.Count; i++)
        {
            RemoteEntityView remote = _remotes[i];
            if (remote.Kind is EntityKind.LootDrop or EntityKind.Projectile or EntityKind.Pet)
            {
                continue;
            }

            if ((int)MathF.Floor(remote.Position.X / _tileSize) == tileX && (int)MathF.Floor(remote.Position.Y / _tileSize) == tileY)
            {
                return true;
            }
        }

        return false;
    }
}
