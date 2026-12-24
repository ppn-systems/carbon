// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Collections.Generic;
using System.Numerics;
using Carbon.Application.World.Players;
using Carbon.Simulation.World;
using Carbon.Application.World.Actors;
using Carbon.Contracts.Entities;
using Carbon.Simulation.ECS;

namespace Carbon.Application.World.Construction;

/// <summary>Who stands on or near a tile, which keeps structures and doors from closing on them. Called only under the world lock.</summary>
internal sealed class TileOccupancy
{
    private const uint PlayerLayer = 1U;
    private const uint MonsterLayer = 2U;
    private const uint NpcLayer = 4U;

    private readonly PlayerRegistry _players;
    private readonly WorldSimulation _simulation;
    private readonly Dictionary<ulong, NpcActorProfile> _actorsByNetworkId;
    private readonly float _tileSize;

    /// <summary>Initializes a new instance of the <see cref="TileOccupancy"/> class.</summary>
    public TileOccupancy(
        PlayerRegistry players,
        WorldSimulation simulation,
        Dictionary<ulong, NpcActorProfile> actors,
        float tileSize)
    {
        _players = players;
        _simulation = simulation;
        _actorsByNetworkId = actors;
        _tileSize = tileSize;
    }

    /// <summary>Gets whether a player, monster or NPC stands on the tile.</summary>
    public bool IsLivingEntityOnTile(int tileX, int tileY) =>
        this.IsEntityOnTile(tileX, tileY, includeHostiles: true);

    /// <summary>Gets whether a player or NPC stands on the tile.</summary>
    public bool IsFriendlyEntityOnTile(int tileX, int tileY) =>
        this.IsEntityOnTile(tileX, tileY, includeHostiles: false);

    /// <summary>Gets whether a monster is close to the door on the tile.</summary>
    public bool IsHostileNearDoor(int tileX, int tileY)
    {
        float radius = 2.5f * _tileSize;
        float radiusSq = radius * radius;
        Vector2 doorCenter = new((tileX + 0.5f) * _tileSize, (tileY + 0.5f) * _tileSize);
        Span<Entity> nearby = stackalloc Entity[32];
        _simulation.OverlapCircle(doorCenter, radius, nearby, out int count, MonsterLayer);
        if (count < nearby.Length)
        {
            for (int i = 0; i < count; i++)
            {
                Vector2 pos = _simulation.Entities.GetTransform(nearby[i]).Position;
                if (Vector2.DistanceSquared(pos, doorCenter) <= radiusSq)
                {
                    return true;
                }
            }

            return false;
        }

        foreach (KeyValuePair<ulong, Actors.NpcActorProfile> kvp in _actorsByNetworkId)
        {
            if (kvp.Value.Kind != EntityKind.Monster)
            {
                continue;
            }

            if (!_simulation.TryGetEntityByNetworkId(kvp.Key, out Entity actorEntity) ||
                !_simulation.Entities.IsAlive(actorEntity) ||
                !_simulation.Entities.HasTransform(actorEntity))
            {
                continue;
            }

            Vector2 pos = _simulation.Entities.GetTransform(actorEntity).Position;
            if (Vector2.DistanceSquared(pos, doorCenter) <= radiusSq)
            {
                return true;
            }
        }

        return false;
    }

    private bool IsEntityOnTile(int tileX, int tileY, bool includeHostiles)
    {
        float invTile = 1f / _tileSize;
        Vector2 tileCenter = new((tileX + 0.5f) * _tileSize, (tileY + 0.5f) * _tileSize);
        uint layerMask = includeHostiles ? (PlayerLayer | MonsterLayer | NpcLayer) : (PlayerLayer | NpcLayer);
        Span<Entity> nearby = stackalloc Entity[32];
        _simulation.OverlapCircle(tileCenter, _tileSize * 0.75f, nearby, out int count, layerMask);
        if (count < nearby.Length)
        {
            for (int i = 0; i < count; i++)
            {
                Vector2 pos = _simulation.Entities.GetTransform(nearby[i]).Position;
                if ((int)MathF.Floor(pos.X * invTile) == tileX && (int)MathF.Floor(pos.Y * invTile) == tileY)
                {
                    return true;
                }
            }

            return false;
        }

        foreach (KeyValuePair<ulong, PlayerState> kvp in _players)
        {
            Entity entity = kvp.Value.Entity;
            if (!_simulation.Entities.IsAlive(entity) || !_simulation.Entities.HasTransform(entity))
            {
                continue;
            }

            Vector2 pos = _simulation.Entities.GetTransform(entity).Position;
            if ((int)MathF.Floor(pos.X * invTile) == tileX && (int)MathF.Floor(pos.Y * invTile) == tileY)
            {
                return true;
            }
        }

        foreach (KeyValuePair<ulong, Actors.NpcActorProfile> kvp in _actorsByNetworkId)
        {
            if (!includeHostiles && kvp.Value.Kind == EntityKind.Monster)
            {
                continue;
            }

            if (!_simulation.TryGetEntityByNetworkId(kvp.Key, out Entity actorEntity) ||
                !_simulation.Entities.IsAlive(actorEntity) ||
                !_simulation.Entities.HasTransform(actorEntity))
            {
                continue;
            }

            Vector2 pos = _simulation.Entities.GetTransform(actorEntity).Position;
            if ((int)MathF.Floor(pos.X * invTile) == tileX && (int)MathF.Floor(pos.Y * invTile) == tileY)
            {
                return true;
            }
        }

        return false;
    }
}
