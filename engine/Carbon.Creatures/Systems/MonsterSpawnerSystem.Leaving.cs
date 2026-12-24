// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Collections.Generic;
using System.Numerics;
using System.Runtime.InteropServices;
using Carbon.AI.Components;
using Carbon.Primitives.Random;
using Carbon.Simulation.ECS;
using Carbon.Simulation.World;

namespace Carbon.Creatures.Systems;

public sealed partial class MonsterSpawnerSystem
{
    // A stream of its own: player streams are keyed by their 32-bit entity ids.
    private const ulong LeaveStream = ulong.MaxValue;

    private readonly List<TrackedMonster> _tracked = new(256);

    // Drops dead monsters, lets idle unseen ones leave (ADR-118 D5, D6) and counts the rest for the players around them.
    private void SweepMonsters(WorldSimulation world, Span<ScanAnchor> anchors, ulong now, uint elapsed)
    {
        EntityRegistry entities = world.Entities;
        bool isNight = this.IsNight;
        float leaveChance = 1f - MathF.Exp(-elapsed / (float)_config.DespawnMeanTicks);
        DeterministicRandom rng = _entropy.KeyAt(now).CreateRandom(GameplayDomain.Spawn, LeaveStream, now);
        float nearSq = _config.DespawnNearDistance * _config.DespawnNearDistance;
        float farSq = _config.DespawnFarDistance * _config.DespawnFarDistance;

        for (int i = _tracked.Count - 1; i >= 0; i--)
        {
            ref TrackedMonster tracked = ref CollectionsMarshal.AsSpan(_tracked)[i];
            Entity monster = tracked.Entity;
            if (!entities.IsAlive(monster) || (entities.HasHealth(monster) && entities.GetHealth(monster).IsDead))
            {
                if (!tracked.Called)
                {
                    this.ChargeKill(anchors, tracked.Position);
                }

                this.RemoveTracked(i);
                continue;
            }

            if (entities.HasTransform(monster))
            {
                tracked.Position = entities.GetTransform(monster).Position;
            }

            if (entities.HasHealth(monster))
            {
                float health = entities.GetHealth(monster).Current;
                if (health < tracked.Health)
                {
                    tracked.HurtUntil = now + _config.DespawnHurtGraceTicks;
                }

                tracked.Health = health;
            }

            float nearestSq = this.NearestPlayer(anchors, tracked.Position, out bool seen);
            if (!seen && now >= tracked.HurtUntil && !IsFighting(entities, monster))
            {
                bool leaves = nearestSq > farSq ||
                    (tracked.NightOnly && !isNight) ||
                    (nearestSq > nearSq && rng.NextFloat() < leaveChance);
                if (leaves)
                {
                    world.DespawnEntity(monster);
                    this.RemoveTracked(i);
                    continue;
                }
            }

            if (!tracked.Called)
            {
                this.Count(anchors, tracked.Position);
            }
        }
    }

    private static bool IsFighting(EntityRegistry entities, Entity monster) =>
        entities.TryGetComponent(monster, out AiBrainComponent brain) &&
        (brain.State is AiState.Chase or AiState.Attack or AiState.Flee || brain.TargetEntity.IsValid);

    private float NearestPlayer(ReadOnlySpan<ScanAnchor> anchors, Vector2 position, out bool seen)
    {
        float nearest = float.MaxValue;
        float sight = this.ViewHalfExtent;
        seen = false;
        for (int e = _index.First(position); e >= 0; e = _index.Next(e))
        {
            Vector2 offset = anchors[_index.AnchorAt(e)].Position - position;
            nearest = MathF.Min(nearest, offset.LengthSquared());
            seen |= MathF.Abs(offset.X) <= sight && MathF.Abs(offset.Y) <= sight;
        }

        return nearest;
    }

    // Adds one monster at the position to the count of every player within the spawn radius.
    private void Count(Span<ScanAnchor> anchors, Vector2 position)
    {
        float radiusSq = _config.SpawnRadius * _config.SpawnRadius;
        for (int e = _index.First(position); e >= 0; e = _index.Next(e))
        {
            ref ScanAnchor anchor = ref anchors[_index.AnchorAt(e)];
            if (Vector2.DistanceSquared(anchor.Position, position) <= radiusSq)
            {
                anchor.Count++;
            }
        }
    }

    // A kill is charged to every player around it, so that standing on one spot is refilled at a capped pace (ADR-118 D3).
    private void ChargeKill(ReadOnlySpan<ScanAnchor> anchors, Vector2 position)
    {
        float radiusSq = _config.SpawnRadius * _config.SpawnRadius;
        for (int e = _index.First(position); e >= 0; e = _index.Next(e))
        {
            int a = _index.AnchorAt(e);
            if (Vector2.DistanceSquared(anchors[a].Position, position) > radiusSq)
            {
                continue;
            }

            ref PlayerSpawnState state = ref CollectionsMarshal.GetValueRefOrNullRef(_players, _anchorEntities[a]);
            if (state.Spent <= 0f)
            {
                state.Ground = anchors[a].Position;
            }

            state.Spent += 1f;
        }
    }

    private void RemoveTracked(int index)
    {
        _tracked[index] = _tracked[^1];
        _tracked.RemoveAt(_tracked.Count - 1);
    }

    private struct TrackedMonster
    {
        public Entity Entity;
        public Vector2 Position;
        public float Health;
        public ulong HurtUntil;
        public bool NightOnly;
        public bool Called;
    }
}
