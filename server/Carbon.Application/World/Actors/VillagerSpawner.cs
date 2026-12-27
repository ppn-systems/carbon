// Copyright (c) 2026 PPN Systems. All rights reserved.

using Carbon.Economy.Settlements;
using System;
using System.Collections.Generic;
using System.Numerics;
using Carbon.AI.Components;
using Carbon.Application.World.Hosting;
using Carbon.Contracts.Entities.Presence;
using Carbon.Economy.Trading;
using Carbon.Progression.Actors;
using Carbon.Simulation.ECS;
using Carbon.Simulation.ECS.Components;
using Carbon.Simulation.World;
using Carbon.Primitives.Time;

namespace Carbon.Application.World.Actors;

/// <summary>
/// Creates the replicated villager (collider, AI brain, health) with its network id and registers its
/// <see cref="NpcActorProfile"/>. Called only under the world lock.
/// </summary>
internal sealed class VillagerSpawner
{
    // A villager stands about between its few steps; a monster on watch keeps the brief stop.
    private const int ShortestRestSeconds = 5;
    private const int LongestRestSeconds = 12;

    private readonly WorldSimulation _simulation;
    private readonly Dictionary<ulong, NpcActorProfile> _actors;
    private readonly NetworkIds _ids;
    private readonly NpcCatalog _npcs;
    private readonly VillagerRest _rest;
    private readonly float _tileSize;
    private readonly VillagerBody _body;

    public VillagerSpawner(
        WorldSimulation simulation,
        Dictionary<ulong, NpcActorProfile> actors,
        NetworkIds ids,
        NpcCatalog npcs,
        VillagerRest rest,
        float tileSize,
        VillagerBody body)
    {
        _simulation = simulation ?? throw new ArgumentNullException(nameof(simulation));
        _actors = actors ?? throw new ArgumentNullException(nameof(actors));
        _ids = ids ?? throw new ArgumentNullException(nameof(ids));
        _npcs = npcs ?? throw new ArgumentNullException(nameof(npcs));
        _rest = rest ?? throw new ArgumentNullException(nameof(rest));
        _tileSize = tileSize;
        _body = body;
    }

    /// <summary>Spawns the villager of a post on a tile.</summary>
    /// <param name="post">Who.</param>
    /// <param name="origin">The settlement, which keys and styles a trader.</param>
    /// <param name="tileX">Tile X to stand on.</param>
    /// <param name="tileY">Tile Y to stand on.</param>
    /// <param name="patrol">How far the villager walks.</param>
    /// <param name="departsAtUnixSeconds">When a visitor leaves, or 0.</param>
    public ulong Spawn(
        in SettlementPost post, in SettlementOrigin origin, int tileX, int tileY, float patrol, long departsAtUnixSeconds = 0L)
    {
        NpcArchetypeSpec spec = _npcs.GetSpec(post.ArchetypeId);
        bool trades = post.TraderProfileId is not null;
        return this.Spawn(new NpcActorProfile(
            EntityKind.Npc,
            spec.ArchetypeId,
            spec.Name,
            spec.Level,
            new Vector2((tileX + 0.5f) * _tileSize, (tileY + 0.5f) * _tileSize),
            post.Health,
            post.Speed,
            spec.Radius,
            0f,
            0U,
            PatrolRadius: patrol,
            TraderProfileId: post.TraderProfileId,
            TraderKey: trades ? TraderKey.Of(origin.TileX, origin.TileY, post.TraderPost) : 0UL,
            TraderStyle: trades ? origin.Style : (byte)0,
            DepartsAtUnixSeconds: departsAtUnixSeconds));
    }

    /// <summary>Spawns a villager with a given profile.</summary>
    public ulong Spawn(in NpcActorProfile meta)
    {
        ulong netId = _ids.Next();
        float radius = meta.Radius > 0f ? meta.Radius : _body.DefaultRadius;
        Entity entity = _simulation.SpawnNetworkEntity(netId, meta.HomePos, radius);
        _simulation.Entities.SetCollider(entity, new Collider2D(ColliderKind.Circle, radius, false, _body.Layer, uint.MaxValue));
        _simulation.Entities.SetVelocity(entity, new Velocity2D(0f, 0f, 5f));
        _simulation.Entities.SetHealth(entity, new HealthComponent(meta.MaxHealth, meta.MaxHealth));

        AiBrainComponent brain = new(
            AiState.Patrol,
            meta.HomePos,
            AggroRadius: 0f,
            AttackRange: 0f,
            LeashRadius: 384f,
            meta.MoveSpeed,
            TargetLayerMask: 0U,
            PatrolRadius: meta.PatrolRadius,
            Pause: new PatrolPause((uint)SimulationTicks.Whole(ShortestRestSeconds, (ulong)_body.TickRate), (uint)SimulationTicks.Whole(LongestRestSeconds, (ulong)_body.TickRate)));
        _simulation.Entities.SetComponent(entity, in brain);

        _rest.Add(entity);
        _actors[netId] = meta;
        return netId;
    }

    /// <summary>Takes a villager out of the world.</summary>
    public void Despawn(ulong networkId)
    {
        if (_simulation.TryGetEntityByNetworkId(networkId, out Entity entity))
        {
            _simulation.DespawnEntity(entity);
        }

        _ = _actors.Remove(networkId);
    }
}
