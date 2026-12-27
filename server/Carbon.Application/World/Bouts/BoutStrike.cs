// Copyright (c) 2026 PPN Systems. All rights reserved.

using Carbon.Application.World.Combat;
using Carbon.Application.World.Duels;
using Carbon.Application.World.Hosting;
using Carbon.Application.World.Players;
using Carbon.Application.World.Progression;
using Carbon.Application.World.StatusEffects;
using Carbon.Combat.Statuses;
using Carbon.Progression.Characters;
using Carbon.Simulation.ECS;
using Carbon.Simulation.ECS.Components;
using Carbon.Simulation.Networking;
using Carbon.Simulation.World;
using System.Numerics;

namespace Carbon.Application.World.Bouts;

/// <summary>The strike of one fighter of a bout (ADR-084, ADR-097) on another. Call under the world lock.</summary>
internal sealed class BoutStrike(
    WorldSimulation simulation,
    CombatService combat,
    StatusEffectService statusEffects,
    EnchantStrikeHooks enchantHooks,
    CharacterProgressionService progression,
    IWorldClock clock,
    BoutDefeat defeat)
{
    /// <summary>
    /// A fighter's melee swing, skill or projectile reaching the opponent: the rules of a hit on a monster for the
    /// attacker, the opponent's armour and evasion, times <see cref="ActiveDuel.DamageFactor"/>. No wear, experience,
    /// threat or reward. The finishing hit leaves 1 HP and ends the duel.
    /// </summary>
    /// <returns><see langword="true"/> when damage was dealt.</returns>
    public bool StrikeOpponentLocked(
        PlayerState attacker,
        PlayerState defender,
        Vector2 attackerPos,
        Vector2 aimDir,
        float damage,
        bool isCritical,
        float knockbackSpeed,
        bool weaponStrike,
        DamageKind kind)
    {
        // ADR-124 D2: a protected fighter is not reached.
        if (attacker.Bout is not { IsFighting: true } || defender.Bout is not { IsFighting: true } || defender.IsProtected(clock.CurrentTick))
        {
            return false;
        }

        Entity target = defender.Entity;
        if (!simulation.Entities.HasTransform(target))
        {
            return false;
        }

        Vector2 targetPos = simulation.Entities.GetTransform(target).Position;
        if (!combat.HasLineOfSight(attackerPos, targetPos))
        {
            return false;
        }

        if (statusEffects.TryGetBuffer(attacker.Entity, out StatusEffectBuffer statuses))
        {
            damage *= statuses.DamageDealtMultiplier;
        }

        ulong attackerId = attacker.Session.PlayerNetworkId;
        ulong targetId = defender.Session.PlayerNetworkId;
        if (weaponStrike)
        {
            damage = enchantHooks.ScaleDamage(attacker, target, targetId, damage);
        }

        HealthComponent hp = simulation.Entities.GetHealth(target);
        float dealt = progression.ResolveIncomingDamage(
            defender, damage, kind, progression.Config.StagePower.GetEquivalentStage(attacker.Power), out bool avoided);
        if (avoided)
        {
            combat.QueueCombatHit(targetPos, attackerId, targetId, 0f, hp.Current, false, false);
            return false;
        }

        dealt *= ActiveDuel.DamageFactor;
        float remaining = hp.Current - dealt;
        bool finishing = remaining < 1f;
        remaining = finishing ? 1f : remaining;

        simulation.Entities.SetHealth(target, new HealthComponent(remaining, hp.Max));
        simulation.MarkDirty(target, EntityDirtyMask.Health);
        attacker.LastCombatDamageTick = clock.CurrentTick;
        defender.LastCombatDamageTick = clock.CurrentTick;
        defender.IsStatsDirty = true;
        if (weaponStrike)
        {
            enchantHooks.OnHit(attacker, target, targetId, hp.Current - remaining, killed: false);
        }

        if (!finishing && knockbackSpeed > 0f && simulation.Entities.HasVelocity(target))
        {
            ref Velocity2D velocity = ref simulation.Entities.GetVelocity(target);
            velocity.Linear = aimDir * knockbackSpeed;
            simulation.MarkDirty(target, EntityDirtyMask.Velocity);
        }

        combat.QueueCombatHit(targetPos, attackerId, targetId, dealt, remaining, isCritical, false);
        if (finishing)
        {
            defeat.DefeatLocked(defender, byEnemy: true);
        }

        return true;
    }
}
