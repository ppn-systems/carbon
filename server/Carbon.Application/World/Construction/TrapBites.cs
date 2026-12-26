// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Numerics;
using Carbon.Application.World.Actors;
using Carbon.Application.World.Combat;
using Carbon.Application.World.Defence;
using Carbon.Application.World.WorldBoss;
using Carbon.Simulation.ECS;
using Carbon.Simulation.ECS.Components;
using Carbon.Simulation.Networking;
using Carbon.Simulation.World;

namespace Carbon.Application.World.Construction;

/// <summary>A monster on a trap is hurt, and the trap wears out. Call on the tick, under the world lock.</summary>
internal sealed class TrapBites(
    WorldSimulation simulation,
    TrapField traps,
    CombatService combat,
    StructureStrikes strikes,
    DefenceGrounds grounds,
    WorldBossService worldBoss)
{
    private const float TrapWear = 1_000f;

    /// <summary>Gets whether a trap stands anywhere.</summary>
    public bool HasTraps => traps.HasTraps;

    /// <summary>Lets the trap under the monster bite; returns whether it killed it.</summary>
    public bool Bite(ulong networkId, NpcActorProfile monster, Entity entity, Vector2 position)
    {
        // ADR-096: a battle monster only touches the plot under attack; RaidSiege drives its siege.
        if (networkId == worldBoss.NetworkId ||
            !traps.TryGetAt(position, out int x, out int y, out float trapDamage) ||
            (monster.IsBattleMonster && grounds.PlotAt(x, y) is null) ||
            !simulation.Entities.HasHealth(entity))
        {
            return false;
        }

        HealthComponent health = simulation.Entities.GetHealth(entity);
        if (health.IsDead)
        {
            return false;
        }

        HealthComponent damaged = new(MathF.Max(0f, health.Current - trapDamage), health.Max);
        simulation.Entities.SetHealth(entity, in damaged);
        simulation.MarkDirty(entity, EntityDirtyMask.Health);
        combat.QueueCombatHit(position, networkId, networkId, trapDamage, damaged.Current, isCritical: false, isKilled: damaged.IsDead);
        _ = strikes.ByMonster(x, y, TrapWear);
        return damaged.IsDead;
    }
}
