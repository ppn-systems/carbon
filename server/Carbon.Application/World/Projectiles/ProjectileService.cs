// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Collections.Generic;
using System.Numerics;
using Carbon.Application.World.Core;
using Carbon.Application.World.Core.Combat;
using Carbon.Physics.Obstacles;
using Carbon.Physics.Shapes;
using Carbon.Simulation.ECS;
using Carbon.Simulation.ECS.Components;
using Carbon.Simulation.World;

namespace Carbon.Application.World.Projectiles;

/// <summary>
/// Owns server projectiles (audit SOLID-1, extracted from <see cref="AuthoritativeWorld"/>): spawning, and each tick's
/// step, which ends a projectile on a wall, on its first hit or when its lifetime runs out. Hit detection is swept along
/// the segment the projectile moved this tick; damage is delegated to the <see cref="IProjectileHitHandler"/> a step is given. Called only
/// from inside the world tick lock.
/// </summary>
internal sealed class ProjectileService
{
    private readonly WorldSimulation _simulation;
    private readonly IWorldPhysics2D _worldPhysics;
    private readonly uint _monsterLayer;
    private readonly NetworkIds _ids;
    private readonly Dictionary<ulong, ProjectileState> _byNetworkId = new();
    private readonly List<(ulong NetworkId, ProjectileState State)> _tickScratch = new(32);
    private readonly List<ulong> _expiredScratch = new(32);
    private readonly Entity[] _overlapScratch = new Entity[32];

    /// <summary>Initializes a new instance of the <see cref="ProjectileService"/> class.</summary>
    public ProjectileService(
        WorldSimulation simulation,
        IWorldPhysics2D worldPhysics,
        uint monsterLayer,
        NetworkIds ids)
    {
        _simulation = simulation ?? throw new ArgumentNullException(nameof(simulation));
        _worldPhysics = worldPhysics ?? throw new ArgumentNullException(nameof(worldPhysics));
        _monsterLayer = monsterLayer;
        _ids = ids ?? throw new ArgumentNullException(nameof(ids));
    }

    /// <summary>Gets the number of projectiles in flight.</summary>
    internal int Count => _byNetworkId.Count;

    /// <summary>Gets the projectile for <paramref name="networkId"/>.</summary>
    public bool TryGet(ulong networkId, out ProjectileState state) => _byNetworkId.TryGetValue(networkId, out state);

    /// <summary>Forgets <paramref name="networkId"/> (its entity was despawned).</summary>
    public void Forget(ulong networkId) => _ = _byNetworkId.Remove(networkId);

    /// <summary>
    /// Spawns a replicated projectile entity at <paramref name="origin"/> and starts tracking it. It leaves
    /// <paramref name="shooter"/>: what hides the one from the other stops it in its first tick (ADR-144).
    /// </summary>
    public Entity Spawn(
        ulong ownerNetworkId,
        ulong ownerConnectionId,
        bool fromPlayer,
        Vector2 shooter,
        Vector2 origin,
        Vector2 velocity,
        ushort visualArchetype,
        float damage,
        bool isCritical,
        uint lifetimeTicks,
        ShotAffliction affliction = default,
        bool isWeaponShot = false,
        uint boutId = 0U,
        Carbon.Progression.Characters.DamageKind damageKind = Carbon.Progression.Characters.DamageKind.Physical,
        MonsterBlow? blow = null)
    {
        ulong netId = _ids.Next();
        Entity proj = _simulation.SpawnNetworkEntity(netId, origin, 4f);
        _simulation.Entities.SetCollider(proj, new Collider2D(ColliderKind.Circle, 4f, true, WorldLayers.Projectile, 0U));
        _simulation.Entities.SetVelocity(proj, new Velocity2D(velocity.X, velocity.Y, 0f));

        _byNetworkId[netId] = new ProjectileState(
            proj,
            ownerNetworkId,
            ownerConnectionId,
            fromPlayer,
            visualArchetype,
            damage,
            isCritical,
            velocity,
            Math.Max(2U, lifetimeTicks),
            affliction,
            isWeaponShot,
            boutId,
            damageKind,
            blow,
            shooter);
        return proj;
    }

    /// <summary>Advances every projectile by one tick (walls, hits, lifetime) and despawns the ones that ended.</summary>
    public void Step(IProjectileHitHandler hits)
    {
        ArgumentNullException.ThrowIfNull(hits);
        if (_byNetworkId.Count == 0)
        {
            return;
        }

        _tickScratch.Clear();
        foreach (KeyValuePair<ulong, ProjectileState> kv in _byNetworkId)
        {
            _tickScratch.Add((kv.Key, kv.Value));
        }

        _expiredScratch.Clear();

        for (int i = 0; i < _tickScratch.Count; i++)
        {
            (ulong netId, ProjectileState shot) = _tickScratch[i];
            if (this.IsOver(in shot, hits))
            {
                _expiredScratch.Add(netId);
            }
            else
            {
                _byNetworkId[netId] = shot with { RemainingTicks = shot.RemainingTicks - 1U, Shooter = null };
            }
        }

        for (int i = 0; i < _expiredScratch.Count; i++)
        {
            ulong netId = _expiredScratch[i];
            if (_byNetworkId.Remove(netId, out ProjectileState removed) &&
                _simulation.Entities.IsAlive(removed.Entity))
            {
                _simulation.DespawnEntity(removed.Entity);
            }
        }
    }

    // Whether a projectile ends this tick: it is gone, behind a wall, on its first hit or out of time.
    private bool IsOver(in ProjectileState shot, IProjectileHitHandler hits)
    {
        if (!_simulation.Entities.IsAlive(shot.Entity) || !_simulation.Entities.HasTransform(shot.Entity))
        {
            return true;
        }

        Vector2 to = _simulation.Entities.GetTransform(shot.Entity).Position;
        Vector2 from = _simulation.Entities.TryGetComponent(shot.Entity, out PreviousTransform2D previous)
            ? previous.Position
            : to;
        return this.IsHidden(shot.Shooter ?? from, to) || this.IsHit(in shot, from, to, hits) || shot.RemainingTicks <= 1U;
    }

    private bool IsHit(in ProjectileState shot, Vector2 from, Vector2 to, IProjectileHitHandler hits)
    {
        if (!shot.FromPlayer)
        {
            return hits.TryHitPlayer(in shot, from, to);
        }

        bool isHit = hits.TryHitOpponent(in shot, from, to, out bool isDuelist);
        if (isDuelist)
        {
            return isHit;
        }

        Entity monster = this.FirstMonsterOn(from, to);
        if (!monster.IsValid)
        {
            return isHit;
        }

        Vector2 heading = shot.Velocity.LengthSquared() > 1e-4f ? Vector2.Normalize(shot.Velocity) : Vector2.UnitX;
        hits.OnMonsterHit(in shot, monster, from, heading);
        return true;
    }

    // The monster a flight from one point to another meets first.
    private Entity FirstMonsterOn(Vector2 from, Vector2 to)
    {
        _simulation.Overlaps.Circle(
            (from + to) * 0.5f, ((to - from).Length() * 0.5f) + 20f, _overlapScratch, out int candidateCount, _monsterLayer);

        Entity first = Entity.Null;
        float firstAt = float.MaxValue;
        for (int i = 0; i < candidateCount; i++)
        {
            Entity candidate = _overlapScratch[i];
            if (!_simulation.Entities.IsAlive(candidate) ||
                !_simulation.Entities.HasHealth(candidate) ||
                !_simulation.Entities.HasTransform(candidate))
            {
                continue;
            }

            Vector2 position = _simulation.Entities.GetTransform(candidate).Position;
            float radius = _simulation.Entities.HasCollider(candidate) ? _simulation.Entities.GetCollider(candidate).Radius : 8f;
            float reach = radius + 5f;
            if (DistancePointToSegmentSq(position, from, to, out float at) <= (reach * reach) && at < firstAt)
            {
                firstAt = at;
                first = candidate;
            }
        }

        return first;
    }

    // Whether something hides the end of a tick's flight from its start; the first starts at the shooter.
    private bool IsHidden(Vector2 from, Vector2 to)
    {
        Vector2 delta = to - from;
        float dist = delta.Length();
        if (dist <= 0.01f)
        {
            return false;
        }

        Ray2D ray = new(from, delta / dist, dist);
        return _worldPhysics.RaycastSight(in ray, out _);
    }

    /// <summary>Squared distance from <paramref name="p"/> to segment <paramref name="a"/>-<paramref name="b"/>, with the segment parameter.</summary>
    public static float DistancePointToSegmentSq(Vector2 p, Vector2 a, Vector2 b, out float t)
    {
        Vector2 ab = b - a;
        float lenSq = ab.LengthSquared();
        if (lenSq <= 1e-6f)
        {
            t = 0f;
            return Vector2.DistanceSquared(p, a);
        }

        t = Math.Clamp(Vector2.Dot(p - a, ab) / lenSq, 0f, 1f);
        return Vector2.DistanceSquared(p, a + (ab * t));
    }
}
