// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Numerics;
using Carbon.Abstractions.World.Snapshots.Combat;
using Carbon.Application.World.Combat.Kills;
using Carbon.Application.World.Players;
using Carbon.Application.World.Replication;
using Carbon.Combat.Statuses;
using Carbon.Simulation.ECS.Components;
using Carbon.Simulation.World;

namespace Carbon.Application.World.Combat.Pulses;

/// <summary>A damage pulse on a monster: a tinted combat hit, and it may be the death of it. Call under the world lock.</summary>
internal sealed class MonsterPulses(WorldSimulation simulation, PlayerRegistry players, MonsterDeath monsters, CombatAnnouncer announcer)
{
    public void PulseLocked(ulong monsterNetId, in StatusPulseEvent pulse)
    {
        HealthComponent hp = simulation.Entities.GetHealth(pulse.Target);
        Vector2 position = simulation.Entities.GetTransform(pulse.Target).Position;
        ulong attackerNetId = simulation.TryGetNetworkIdentity(pulse.Caster, out NetworkIdentity caster) ? caster.NetworkId : 0UL;
        bool killed = hp.Current <= 0f;
        if (players.TryGetByEntity(simulation, pulse.Caster, out PlayerState? dotCaster))
        {
            monsters.OnPulse(dotCaster, monsterNetId, pulse.Applied, killed);
        }

        announcer.QueueCombatHit(
            position,
            new CombatHitSnapshot(
                AttackerNetworkId: attackerNetId,
                DefenderNetworkId: monsterNetId,
                Damage: pulse.Applied,
                RemainingHealth: MathF.Max(0f, hp.Current),
                IsCritical: false,
                IsKilled: killed,
                StatusEffectId: (ushort)pulse.EffectId,
                StatusEffectLevel: pulse.Level));

        if (killed)
        {
            monsters.Die(pulse.Target);
        }
    }
}
