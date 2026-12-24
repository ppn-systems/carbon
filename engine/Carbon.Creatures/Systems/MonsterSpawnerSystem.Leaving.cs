// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Collections.Generic;
using System.Numerics;
using System.Runtime.InteropServices;
using Carbon.AI.Components;
using Carbon.Primitives.Random;
using Carbon.Simulation.ECS;
using Carbon.Simulation.ECS.Components;
using Carbon.Simulation.World;

namespace Carbon.Creatures.Systems;

public sealed partial class MonsterSpawnerSystem
{
    // A stream of its own: player streams are keyed by their 32-bit entity ids.
    private const ulong LeaveStream = ulong.MaxValue;

    // A kept position is at most this many scans old.
    private const int RefreshSlices = 8;

    private readonly List<TrackedMonster> _tracked = new(256);

    // Drops dead monsters, lets idle unseen ones leave (ADR-118 D5, D6) and counts the rest for the players around them.
    // There can be many thousands, and reading a monster's components is most of the cost, so a scan goes by the position
    // it kept and reads one monster in RefreshSlices afresh. Nothing leaves without being read again first.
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
            if (!entities.IsAlive(monster))
            {
                this.Forget(anchors, i);
                continue;
            }

            bool fresh = ((ulong)i + _scan) % RefreshSlices == 0UL;
            if (fresh && !this.Refresh(entities, ref tracked, now))
            {
                this.Forget(anchors, i);
                continue;
            }

            float nearestSq = this.Tally(anchors, tracked.Position, tracked.Called ? 0 : 1, out bool seen);
            if (seen)
            {
                continue;
            }

            bool mayLeave = nearestSq > farSq ||
                (tracked.NightOnly && !isNight) ||
                (nearestSq > nearSq && rng.NextFloat() < leaveChance);
            if (!mayLeave)
            {
                continue;
            }

            Vector2 kept = tracked.Position;
            bool alive = fresh || this.Refresh(entities, ref tracked, now);
            bool stays = alive && (now < tracked.HurtUntil || IsFighting(entities, monster) ||
                (tracked.Position != kept && this.IsStillAround(tracked.Position, nearestSq > farSq, tracked.NightOnly && !isNight)));
            if (stays)
            {
                continue;
            }

            _ = this.Tally(anchors, kept, tracked.Called ? 0 : -1, out _);
            if (alive)
            {
                world.DespawnEntity(monster);
                this.RemoveTracked(i);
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
    private bool IsStillAround(Vector2 position, bool wasFar, bool nightOnlyByDay)
    {
        float nearestSq = float.MaxValue;
        float sight = this.ViewHalfExtent;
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
            this.ChargeKill(anchors, tracked.Position);
        }

        this.RemoveTracked(index);
    }

    private static bool IsFighting(EntityRegistry entities, Entity monster) =>
        entities.TryGetComponent(monster, out AiBrainComponent brain) &&
        (brain.State is AiState.Chase or AiState.Attack or AiState.Flee || brain.TargetEntity.IsValid);

    // Adds to the monster count of every player within the spawn radius of the position and returns the squared distance
    // of the nearest one. A monster some player can see stays, so its distance is not finished.
    private float Tally(Span<ScanAnchor> anchors, Vector2 position, int add, out bool seen)
    {
        float radiusSq = _config.SpawnRadius * _config.SpawnRadius;
        float sight = this.ViewHalfExtent;
        float seenSq = 2f * sight * sight; // the corners of the view
        float nearest = float.MaxValue;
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
                anchors[entry.Anchor].Count += add;
            }

            if (distanceSq <= seenSq)
            {
                seen |= MathF.Abs(offset.X) <= sight && MathF.Abs(offset.Y) <= sight;
            }
        }

        return nearest;
    }

    // A kill is charged to every player around it, so that standing on one spot is refilled at a capped pace (ADR-118 D3).
    private void ChargeKill(ReadOnlySpan<ScanAnchor> anchors, Vector2 position)
    {
        float radiusSq = _config.SpawnRadius * _config.SpawnRadius;
        foreach (ref readonly AnchorIndex.Entry entry in _index.Around(position))
        {
            int a = entry.Anchor;
            if (Vector2.DistanceSquared(entry.Position, position) > radiusSq)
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
