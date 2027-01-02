// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Collections.Generic;
using System.Numerics;
using System.Runtime.InteropServices;
using Carbon.AI.Components;
using Carbon.Combat.Statuses;
using Carbon.Creatures.Definitions;
using Carbon.Creatures.Spawning.Config;
using Carbon.Primitives.Random;
using Carbon.Simulation.ECS;
using Carbon.Simulation.ECS.Components;
using Carbon.Simulation.World;

namespace Carbon.Creatures.Spawning;

/// <summary>
/// The only writer of the list of monsters that may leave: it reads them again, counts them around the players, lets
/// them leave, and rests and wakes them. The players' view is passed as <c>sight</c>, its half extent on each axis.
/// </summary>
internal sealed class WanderingMonsters
{
    // A stream of its own: player streams are keyed by their 32-bit entity ids.
    private const ulong LeaveStream = ulong.MaxValue;

    // A kept position is at most this many scans old.
    private const int RefreshSlices = 8;

    // What a player covers in more than one scan at mount speed, so a monster wakes before it could matter.
    private const float WakeMargin = 192f;

    private readonly SpawningConfig _config;
    private readonly IGameplayEntropy _entropy;
    private readonly AnchorIndex _index;
    private readonly SpawnBudgets _budgets;
    private readonly List<TrackedMonster> _tracked = new(256);

    /// <summary>Initializes a new instance of the <see cref="WanderingMonsters"/> class.</summary>
    public WanderingMonsters(SpawningConfig config, IGameplayEntropy entropy, AnchorIndex index, SpawnBudgets budgets)
    {
        _config = config;
        _entropy = entropy;
        _index = index;
        _budgets = budgets;
    }

    /// <summary>Gets the number of live monsters on the list.</summary>
    public int Count => _tracked.Count;

    /// <summary>Gets whether one that lies under the lava is already within <paramref name="distance"/>.</summary>
    public bool HasLurkerWithin(Vector2 position, float distance)
    {
        float reach = distance * distance;
        foreach (ref readonly TrackedMonster tracked in CollectionsMarshal.AsSpan(_tracked))
        {
            if (tracked.Lurks && Vector2.DistanceSquared(tracked.Position, position) < reach)
            {
                return true;
            }
        }

        return false;
    }

    /// <summary>Takes over a monster another one called: it leaves as the others do, and counts for no budget.</summary>
    public void AddCalled(Entity monster) => _tracked.Add(new TrackedMonster { Entity = monster, Called = true });

    /// <summary>
    /// Lists a monster just placed, counts it for the players around it, and puts it to rest when none of them is near.
    /// </summary>
    public void Add(
        WorldSimulation world,
        Span<ScanAnchor> anchors,
        Entity monster,
        MonsterDefinition def,
        Vector2 position,
        bool nightOnly,
        float sight)
    {
        TrackedMonster tracked = new()
        {
            Entity = monster,
            Position = position,
            Health = world.Entities.GetHealth(monster).Max,
            NightOnly = nightOnly,
            Lurks = def.Behavior.LurksInLava,
            Notice = this.NoticeRange(def),
        };
        if (!this.Tally(anchors, position, 1, sight + tracked.Notice, sight, out _).Near)
        {
            Rest(world, ref tracked);
        }

        _tracked.Add(tracked);
    }

    /// <summary>
    /// Drops dead monsters, lets idle unseen ones leave (ADR-118 D5, D6), rests and wakes the others (D10) and counts
    /// those that stay for the players around them.
    /// </summary>
    // There can be many thousands, and reading a monster's components is most of the cost, so a scan goes by the position
    // it kept and reads one monster in RefreshSlices afresh. Nothing leaves without being read again first.
    public void Sweep(WorldSimulation world, Span<ScanAnchor> anchors, ulong now, uint elapsed, ulong scan, bool isNight, float sight)
    {
        EntityRegistry entities = world.Entities;
        float leaveChance = 1f - MathF.Exp(-elapsed / (float)_config.DespawnMeanTicks);
        DeterministicRandom rng = _entropy.KeyAt(now).CreateRandom(GameplayDomain.Spawn, LeaveStream, now);
        float nearSq = _config.DespawnNearDistance * _config.DespawnNearDistance;
        float farSq = _config.DespawnFarDistance * _config.DespawnFarDistance;

        for (int i = _tracked.Count - 1; i >= 0; i--)
        {
            ref TrackedMonster tracked = ref CollectionsMarshal.AsSpan(_tracked)[i];
            Entity monster = tracked.Entity;
            if (!entities.IsAlive(monster))
            {
                this.Forget(anchors, i);
                continue;
            }

            bool fresh = ((ulong)i + scan) % RefreshSlices == 0UL;
            if (fresh && !this.Refresh(entities, ref tracked, now))
            {
                this.Forget(anchors, i);
                continue;
            }

            Surroundings around = this.Tally(anchors, tracked.Position, tracked.Called ? 0 : 1, sight + tracked.Notice, sight, out bool seen);
            this.RestOrWake(world, ref tracked, around.Near, fresh, now);
            if (seen)
            {
                continue;
            }

            float nearestSq = around.NearestSq;
            bool mayLeave = nearestSq > farSq ||
                (around.Surplus && rng.NextFloat() < leaveChance) ||
                (tracked.NightOnly && !isNight) ||
                (nearestSq > nearSq && rng.NextFloat() < leaveChance);
            if (!mayLeave)
            {
                continue;
            }

            bool surplus = around.Surplus;
            Vector2 kept = tracked.Position;
            bool alive = fresh || this.Refresh(entities, ref tracked, now);
            bool stays = alive && (now < tracked.HurtUntil || IsFighting(entities, monster) ||
                (tracked.Position != kept && this.IsStillAround(tracked.Position, surplus || nearestSq > farSq, surplus || (tracked.NightOnly && !isNight), sight)));
            if (stays)
            {
                continue;
            }

            _ = this.Tally(anchors, kept, tracked.Called ? 0 : -1, 0f, sight, out _);
            if (alive)
            {
                world.DespawnEntity(monster);
                this.RemoveAt(i);
            }
            else
            {
                this.Forget(anchors, i);
            }
        }
    }

    // Reads the monster again: where it is and whether it was hurt since the last reading. False when it has died.
    private bool Refresh(EntityRegistry entities, ref TrackedMonster tracked, ulong now)
    {
        Entity monster = tracked.Entity;
        if (entities.HasTransform(monster))
        {
            tracked.Position = entities.GetTransform(monster).Position;
        }

        if (entities.HasHealth(monster))
        {
            HealthComponent health = entities.GetHealth(monster);
            if (health.IsDead)
            {
                return false;
            }

            if (health.Current < tracked.Health)
            {
                tracked.HurtUntil = now + _config.DespawnHurtGraceTicks;
            }

            tracked.Health = health.Current;
        }

        return true;
    }

    // Whether a monster that moved since the position it was judged by still has a reason to stay where it is now.
    private bool IsStillAround(Vector2 position, bool wasFar, bool nightOnlyByDay, float sight)
    {
        float nearestSq = float.MaxValue;
        foreach (ref readonly AnchorIndex.Entry entry in _index.Around(position))
        {
            Vector2 offset = entry.Position - position;
            if (MathF.Abs(offset.X) <= sight && MathF.Abs(offset.Y) <= sight)
            {
                return true;
            }

            nearestSq = MathF.Min(nearestSq, offset.LengthSquared());
        }

        float limit = wasFar ? _config.DespawnFarDistance : _config.DespawnNearDistance;
        return !nightOnlyByDay && nearestSq <= limit * limit;
    }

    // Removes a monster that died or was removed by somebody else, and charges the players around it for the kill.
    private void Forget(ReadOnlySpan<ScanAnchor> anchors, int index)
    {
        TrackedMonster tracked = _tracked[index];
        if (!tracked.Called)
        {
            _budgets.ChargeKill(anchors, tracked.Position);
        }

        this.RemoveAt(index);
    }

    private static bool IsFighting(EntityRegistry entities, Entity monster) =>
        entities.TryGetComponent(monster, out AiBrainComponent brain) &&
        (brain.State is AiState.Chase or AiState.Attack or AiState.Flee || brain.TargetEntity.IsValid);

    // Adds to the monster count of every player within the spawn radius of the position and tells what is around it.
    // A monster some player can see stays, so its surroundings are not finished.
    private Surroundings Tally(Span<ScanAnchor> anchors, Vector2 position, int add, float wakeRange, float sight, out bool seen)
    {
        float radiusSq = _config.SpawnRadius * _config.SpawnRadius;
        float closeSq = 2f * wakeRange * wakeRange; // the corners of the wider square
        float nearest = float.MaxValue;
        bool near = false;
        bool counted = false;
        bool over = true;
        seen = false;
        foreach (ref readonly AnchorIndex.Entry entry in _index.Around(position))
        {
            Vector2 offset = entry.Position - position;
            float distanceSq = offset.LengthSquared();
            if (distanceSq < nearest)
            {
                nearest = distanceSq;
            }

            if (distanceSq <= radiusSq)
            {
                ref ScanAnchor anchor = ref anchors[entry.Anchor];
                anchor.Count += add;
                counted = true;
                over &= anchor.IsOver;
            }

            if (distanceSq <= closeSq)
            {
                float across = MathF.Max(MathF.Abs(offset.X), MathF.Abs(offset.Y));
                near |= across <= wakeRange;
                seen |= across <= sight;
            }
        }

        return new Surroundings(nearest, near, counted && over);
    }

    private void RemoveAt(int index)
    {
        _tracked[index] = _tracked[^1];
        _tracked.RemoveAt(_tracked.Count - 1);
    }

    private float NoticeRange(MonsterDefinition def)
    {
        float night = MathF.Max(def.Behavior.NightAggroMultiplier, 1.25f) * _config.BloodMoon.AggroMultiplierBonus;
        return (def.AggroRange * night) + WakeMargin;
    }

    // Lets a monster that no player could see or be noticed by skip its thinking, moving and colliding (ADR-118 D10).
    // Waking goes by the position kept, which is exact for a monster at rest; going to rest reads the monster first.
    private void RestOrWake(WorldSimulation world, ref TrackedMonster tracked, bool near, bool fresh, ulong now)
    {
        if (near)
        {
            if (tracked.Resting)
            {
                _ = world.Entities.RemoveComponent<Dormant>(tracked.Entity);
                tracked.Resting = false;
            }
        }
        else if (fresh)
        {
            if (!tracked.Called && now >= tracked.HurtUntil && IsIdle(world.Entities, tracked.Entity))
            {
                Rest(world, ref tracked);
            }
            else if (tracked.Resting)
            {
                _ = world.Entities.RemoveComponent<Dormant>(tracked.Entity);
                tracked.Resting = false;
            }
        }
    }

    private static void Rest(WorldSimulation world, ref TrackedMonster tracked)
    {
        world.SetLinearVelocity(tracked.Entity, Vector2.Zero);
        world.Entities.SetComponent(tracked.Entity, default(Dormant));
        tracked.Resting = true;
    }

    // Not fighting, not on its way home and under no timed effect.
    private static bool IsIdle(EntityRegistry entities, Entity monster) =>
        (!entities.TryGetComponent(monster, out AiBrainComponent brain) ||
         (brain.State is AiState.Idle or AiState.Patrol or AiState.Hidden && !brain.TargetEntity.IsValid && !brain.Marches)) &&
        (!entities.GetAttachmentStore<StatusEffectBuffer>().TryGet(monster, out StatusEffectBuffer? effects) ||
         effects is null || effects.Count == 0);
}
