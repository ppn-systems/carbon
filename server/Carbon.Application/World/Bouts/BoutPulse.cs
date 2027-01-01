// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using Carbon.Abstractions.World.Snapshots.Combat;
using Carbon.Application.World.Duels;
using Carbon.Application.World.Players;
using Carbon.Application.World.Players.Activities;
using Carbon.Application.World.Replication;
using Carbon.Combat.Statuses;
using Carbon.Simulation.ECS.Components;
using Carbon.Simulation.World;

namespace Carbon.Application.World.Bouts;

/// <summary>A damage pulse on a fighter of a bout, already applied by the status system. Call under the world lock.</summary>
internal sealed class BoutPulse(WorldSimulation simulation, CombatAnnouncer announcer, BoutDefeat defeat)
{
    /// <summary>Scales a pulse the opponent caused, shows it, and defeats the fighter it brings down (ADR-084 D4, D6).</summary>
    public void SettleLocked(PlayerState state, BoutFighter fighter, in StatusPulseEvent pulse)
    {
        HealthComponent hp = simulation.Entities.GetHealth(state.Entity);

        // A pulse the opponent's strike caused does the same share as the strike. Scale the pulse itself, not what it
        // removed: that is capped at the health left, so sharing it out would never finish a fighter.
        float applied = pulse.Applied;
        if (applied > 0f && fighter.IsOpponent(pulse.Caster))
        {
            float before = hp.Current + applied;
            float nominal = pulse.IsPercentMaxHealth ? pulse.TotalMagnitude * hp.Max : pulse.TotalMagnitude;
            float floor = StatusPulseRule.Floor(before, pulse.Lethal);
            float after = MathF.Max(floor, before - (nominal * ActiveDuel.DamageFactor));
            applied = before - after;
            hp = new HealthComponent(after, hp.Max);
            simulation.Entities.SetHealth(state.Entity, hp);
        }

        announcer.QueueCombatHit(
            simulation.Entities.GetTransform(state.Entity).Position,
            new CombatHitSnapshot(
                AttackerNetworkId: simulation.TryGetNetworkIdentity(pulse.Caster, out NetworkIdentity caster)
                    ? caster.NetworkId
                    : state.Session.PlayerNetworkId,
                DefenderNetworkId: state.Session.PlayerNetworkId,
                Damage: applied,
                RemainingHealth: MathF.Max(1f, hp.Current),
                IsCritical: false,
                IsKilled: false,
                StatusEffectId: (ushort)pulse.EffectId,
                StatusEffectLevel: pulse.Level));

        // A guild war fighter who already stands down takes no further harm.
        if (hp.Current < 1f && !fighter.IsFighting && fighter is not DuelFighter)
        {
            simulation.Entities.SetHealth(state.Entity, new HealthComponent(1f, hp.Max));
        }
        else if (hp.Current <= 0f)
        {
            defeat.DefeatLocked(state, byEnemy: fighter.IsOpponent(pulse.Caster));
        }
    }
}
