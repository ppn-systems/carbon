// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Numerics;
using Carbon.Abstractions.World;
using Carbon.Application.World.Players;
using Carbon.Contracts.Common;
using Carbon.Simulation.World;
using System.Diagnostics.CodeAnalysis;
using Carbon.Application.World.Combat;
using Carbon.Maps.Props;
using Carbon.Maps.Streaming;
using Carbon.Simulation.ECS;

namespace Carbon.Application.World.Construction;

/// <summary>Whether a player can reach a tile to work on it. Called only under the world lock.</summary>
internal sealed class TileReach
{
    private readonly PlayerRegistry _players;
    private readonly WorldSimulation _simulation;
    private readonly ChunkWorld2D _chunkWorld;
    private readonly ConstructionService _construction;
    private readonly CombatService _combat;
    private readonly float _tileSize;

    /// <summary>Initializes a new instance of the <see cref="TileReach"/> class.</summary>
    public TileReach(
        PlayerRegistry players,
        WorldSimulation simulation,
        ChunkWorld2D chunkWorld,
        ConstructionService construction,
        CombatService combat,
        float tileSize)
    {
        _players = players;
        _simulation = simulation;
        _chunkWorld = chunkWorld;
        _construction = construction;
        _combat = combat;
        _tileSize = tileSize;
    }

    /// <summary>Gets the player when alive and the tile is in reach and sight; otherwise says why not.</summary>
    public bool TryResolveAlivePlayer(
        ulong connectionId,
        int tileX,
        int tileY,
        [NotNullWhen(true)] out PlayerState? state,
        out WorldMutationOutcome failure)
    {
        if (!_players.TryGetByConnection(connectionId, out state) || state.IsDead)
        {
            failure = new WorldMutationOutcome(OpStatus.Forbidden, 0);
            return false;
        }

        if (!this.IsInSight(state.Entity, tileX, tileY))
        {
            failure = new WorldMutationOutcome(OpStatus.OutOfRange, 0);
            return false;
        }

        failure = default;
        return true;
    }

    /// <summary>Gets whether the tile is in reach and in sight.</summary>
    public bool IsInSight(Entity entity, int tileX, int tileY) =>
        this.IsWithinRange(entity, tileX, tileY) &&
        this.HasLineOfSight(entity, tileX, tileY);

    /// <summary>Gets whether the tile is within the build reach.</summary>
    public bool IsWithinRange(Entity entity, int tileX, int tileY)
    {
        if (!_simulation.Entities.IsAlive(entity) || !_simulation.Entities.HasTransform(entity))
        {
            return false;
        }

        Vector2 pos = _simulation.Entities.GetTransform(entity).Position;
        Vector2 tileCenter = new((tileX + 0.5f) * _tileSize, (tileY + 0.5f) * _tileSize);
        float maxDist = _construction.Catalog.Rules.PlacementReachTiles * _tileSize; // structures.json (audit DUP-1)
        return Vector2.DistanceSquared(pos, tileCenter) <= (maxDist * maxDist);
    }

    // The line of sight a melee hit needs (CombatService.HasLineOfSight, one definition), to the nearest point of the
    // tile: a prop on a solid tile cannot block the ray to itself.
    private bool HasLineOfSight(Entity entity, int tileX, int tileY)
    {
        if (!_simulation.Entities.IsAlive(entity) || !_simulation.Entities.HasTransform(entity))
        {
            return false;
        }

        Vector2 pos = _simulation.Entities.GetTransform(entity).Position;
        Vector2 nearest = new(
            Math.Clamp(pos.X, tileX * _tileSize, (tileX + 1) * _tileSize),
            Math.Clamp(pos.Y, tileY * _tileSize, (tileY + 1) * _tileSize));
        if (_chunkWorld.TryGetPropAt(tileX, tileY, out MapProp prop) && prop.HasCollision)
        {
            Vector2 propCenter = prop.CollisionCenter;
            float clearRadius = prop.CollisionRadius + 1f;
            if (Vector2.DistanceSquared(nearest, propCenter) < clearRadius * clearRadius)
            {
                Vector2 fromProp = pos - propCenter;
                float distFromProp = fromProp.Length();
                if (distFromProp <= clearRadius)
                {
                    return true;
                }

                nearest = prop.WorldPosition + (fromProp / distFromProp * clearRadius);
            }
        }

        return _combat.HasLineOfSight(pos, nearest);
    }
}
