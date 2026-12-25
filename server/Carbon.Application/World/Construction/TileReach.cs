// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Numerics;
using Carbon.Abstractions.World;
using Carbon.Application.World.Players;
using Carbon.Contracts.Common;
using Carbon.Maps.Building;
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

    /// <summary>Gets <c>structures.json</c>'s <c>placementReachTiles</c> (audit DUP-1).</summary>
    public float PlacementReachTiles => _construction.Catalog.Rules.PlacementReachTiles;

    private ThingReach BuildReach => new(this.PlacementReachTiles, ReachMeasure.ToTileCentre);

    /// <summary>Gets the player when alive and the tile is in build reach and sight; otherwise says why not.</summary>
    public bool TryResolveAlivePlayer(
        ulong connectionId,
        int tileX,
        int tileY,
        [NotNullWhen(true)] out PlayerState? state,
        out WorldMutationOutcome failure) =>
        this.TryResolveAlivePlayer(connectionId, tileX, tileY, this.BuildReach, out state, out failure);

    /// <summary>Gets the player when alive and the tile is within <paramref name="reach"/> and in sight; otherwise says why not.</summary>
    public bool TryResolveAlivePlayer(
        ulong connectionId,
        int tileX,
        int tileY,
        ThingReach reach,
        [NotNullWhen(true)] out PlayerState? state,
        out WorldMutationOutcome failure)
    {
        if (!_players.TryGetByConnection(connectionId, out state) || state.IsDead)
        {
            failure = new WorldMutationOutcome(OpStatus.Forbidden, 0);
            return false;
        }

        if (!this.IsWithin(state.Entity, tileX, tileY, reach) || !this.HasLineOfSight(state.Entity, tileX, tileY))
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
    public bool IsWithinRange(Entity entity, int tileX, int tileY) => this.IsWithin(entity, tileX, tileY, this.BuildReach);

    private bool IsWithin(Entity entity, int tileX, int tileY, ThingReach reach) =>
        _simulation.Entities.IsAlive(entity) && _simulation.Entities.HasTransform(entity) &&
        reach.Covers(_simulation.Entities.GetTransform(entity).Position, _tileSize, tileX, tileY);

    /// <summary>
    /// Gets whether nothing hides <paramref name="point"/>, on the tile (<paramref name="tileX"/>,
    /// <paramref name="tileY"/>), from <paramref name="from"/>: the line of sight a melee hit needs
    /// (CombatService.HasLineOfSight, one definition). A prop on that tile cannot block the ray to itself.
    /// </summary>
    public bool HasClearLine(Vector2 from, Vector2 point, int tileX, int tileY)
    {
        if (_chunkWorld.TryGetPropAt(tileX, tileY, out MapProp prop) && prop.HasCollision)
        {
            Vector2 propCenter = prop.CollisionCenter;
            float clearRadius = prop.CollisionRadius + 1f;
            if (Vector2.DistanceSquared(point, propCenter) < clearRadius * clearRadius)
            {
                Vector2 fromProp = from - propCenter;
                float distFromProp = fromProp.Length();
                if (distFromProp <= clearRadius)
                {
                    return true;
                }

                point = propCenter + (fromProp / distFromProp * clearRadius);
            }
        }

        return _combat.HasLineOfSight(from, point);
    }

    // The clear line to the nearest point of the tile.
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
        return this.HasClearLine(pos, nearest, tileX, tileY);
    }
}
