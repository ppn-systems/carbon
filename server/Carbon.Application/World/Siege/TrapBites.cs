// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Collections.Generic;
using System.Numerics;
using Carbon.Application.World.Actors;
using Carbon.Application.World.Combat.Kills;
using Carbon.Application.World.Construction.Damage;
using Carbon.Application.World.Grounds;
using Carbon.Application.World.Replication;
using Carbon.Application.World.WorldBoss;
using Carbon.Simulation.ECS;
using Carbon.Simulation.ECS.Components;
using Carbon.Simulation.Networking;
using Carbon.Simulation.World;

namespace Carbon.Application.World.Siege;

/// <summary>A monster on a trap is hurt, and the trap wears out. Call on the tick, under the world lock.</summary>
internal sealed class TrapBites(
    WorldSimulation simulation,
    TrapField traps,
    CombatAnnouncer announcer,
    StructureStrikes strikes,
    DefenceGrounds grounds,
    WorldBossFight worldBoss,
    MonsterDeath deaths)
{
    private const float TrapWear = 1_000f;

    private readonly List<ulong> _killed = new(4);

    /// <summary>Lets the trap under the monster bite; returns whether it killed it. The dead stay until <see cref="BuryLocked"/>.</summary>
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
        announcer.QueueCombatHit(position, networkId, networkId, trapDamage, damaged.Current, isCritical: false, isKilled: damaged.IsDead);
        _ = strikes.ByMonster(x, y, TrapWear);
        if (damaged.IsDead)
        {
            _killed.Add(networkId);
        }

        return damaged.IsDead;
    }

    /// <summary>Lets the monsters the traps killed die. Apart from the bites: a death takes its actor out of the table.</summary>
    public void BuryLocked()
    {
        for (int i = 0; i < _killed.Count; i++)
        {
            if (simulation.TryGetEntityByNetworkId(_killed[i], out Entity dead))
            {
                deaths.Die(dead);
            }
        }

        _killed.Clear();
    }
}
