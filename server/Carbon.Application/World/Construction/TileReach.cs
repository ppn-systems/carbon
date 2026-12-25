// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Numerics;
using Carbon.Abstractions.World;
using Carbon.AI.Navigation;
using Carbon.Maps.Data;
using Carbon.Maps.Hydrology;
using Carbon.Maps.Navigation;
using Carbon.Physics.Obstacles;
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
    /// Gets whether nothing hides what lies at <paramref name="point"/> from <paramref name="from"/>. What shares a tile with
    /// something solid (rock, a wall, a station, a stump) is seen when that tile is, as a chest or a door on it would be.
    /// Deep water is solid to the sight ray, so with either end on it the line is read from the grids, as a water creature
    /// reads it: water hides nothing, rock, buildings and props still do.
    /// </summary>
    public bool HasClearLine(Vector2 from, Vector2 point)
    {
        int tileX = (int)MathF.Floor(point.X / _tileSize);
        int tileY = (int)MathF.Floor(point.Y / _tileSize);
        ITileWalkabilityGrid land = _chunkWorld.NavGrid;
        ITileWalkabilityGrid swim = land.ForTerrainMask(~(TerrainMask.DeepWater | TerrainMask.Grounded));
        if (!this.IsDeepWater(land, swim, from) && !this.IsDeepWater(land, swim, point))
        {
            return _combat.HasLineOfSight(from, point) || (this.IsSolid(tileX, tileY) && this.HasClearLine(from, tileX, tileY));
        }

        if (this.IsSolid(tileX, tileY))
        {
            // Just short of the solid tile, on the side that looks.
            Vector2 face = new(
                Math.Clamp(from.X, tileX * _tileSize, (tileX + 1) * _tileSize),
                Math.Clamp(from.Y, tileY * _tileSize, (tileY + 1) * _tileSize));
            point = face == from ? from : face + Vector2.Normalize(from - face);
        }

        return WaterSight.IsClear(swim, land, from, point, _tileSize);
    }

    // Rock and the sky's void, a wall or a station, a prop one walks into. Deep water is told apart: it hides nothing.
    private bool IsSolid(int tileX, int tileY)
    {
        MapTile tile = _chunkWorld.PeekTileAtWorld(tileX, tileY);
        return (tile.IsSolid && !WaterWading.IsWater(tile.Biome)) ||
            _chunkWorld.Buildings.IsSolidAt(tileX, tileY) ||
            (_chunkWorld.TryGetPropAt(tileX, tileY, out MapProp prop) && prop.HasCollision);
    }

    private bool IsDeepWater(ITileWalkabilityGrid land, ITileWalkabilityGrid swim, Vector2 at)
    {
        int tileX = (int)MathF.Floor(at.X / _tileSize);
        int tileY = (int)MathF.Floor(at.Y / _tileSize);
        return !land.IsWalkable(tileX, tileY) && swim.IsWalkable(tileX, tileY);
    }

    private bool HasLineOfSight(Entity entity, int tileX, int tileY) =>
        _simulation.Entities.IsAlive(entity) && _simulation.Entities.HasTransform(entity) &&
        this.HasClearLine(_simulation.Entities.GetTransform(entity).Position, tileX, tileY);

    // The line of sight a melee hit needs (CombatService.HasLineOfSight, one definition), to the nearest point of the
    // tile: a prop on a solid tile cannot block the ray to itself.
    private bool HasClearLine(Vector2 pos, int tileX, int tileY)
    {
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

                nearest = propCenter + (fromProp / distFromProp * clearRadius);
            }
        }

        return _combat.HasLineOfSight(pos, nearest);
    }
}
