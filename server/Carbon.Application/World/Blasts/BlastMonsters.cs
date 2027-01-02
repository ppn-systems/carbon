// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Numerics;
using Carbon.Application.World.Combat.Damage;
using Carbon.Application.World.Core;
using Carbon.Application.World.Players;
using Carbon.Items.Definitions;
using Carbon.Simulation.ECS;
using Carbon.Simulation.World;

namespace Carbon.Application.World.Blasts;

/// <summary>
/// The monsters in reach of a blast, each struck as by a blow of the thrower from where it went off, so credit, loot and
/// quests follow (ADR-228 D7); a wall between shields, by the line of sight <see cref="MonsterDamage"/> asks of every blow.
/// Call under the world lock.
/// </summary>
internal sealed class BlastMonsters(WorldSimulation simulation, MonsterDamage damage)
{
    private const int TargetCap = 64;
    private const float KnockbackSpeed = 135f;

    private readonly Entity[] _targets = new Entity[TargetCap];

    public void Strike(PlayerState thrower, Vector2 at, float radius, ItemChargeConfig charge)
    {
        simulation.Overlaps.Circle(at, radius, _targets, out int count, WorldLayers.Monster);
        for (int i = 0; i < count; i++)
        {
            Entity target = _targets[i];
            if (!simulation.Entities.IsAlive(target) || !simulation.Entities.HasTransform(target))
            {
                continue;
            }

            Vector2 away = simulation.Entities.GetTransform(target).Position - at;
            if (away.LengthSquared() > radius * radius)
            {
                continue;
            }

            Vector2 push = away.LengthSquared() > 1e-4f ? Vector2.Normalize(away) : Vector2.Zero;
            _ = damage.ApplyMonsterHits(
                thrower,
                new ReadOnlySpan<Entity>(in _targets[i]),
                new PlayerBlow(From: at, Aim: push, Damage: charge.MonsterDamage, IsCritical: false, KnockbackSpeed: KnockbackSpeed));
        }
    }
}
