// Copyright (c) 2026 PPN Systems. All rights reserved.

using Carbon.Abstractions.Chat;
using Carbon.Application.World.Combat;
using Carbon.Application.World.Duels;
using Carbon.Application.World.Hosting;
using Carbon.Application.World.Players;
using Carbon.Application.World.Progression;
using Carbon.Application.World.StatusEffects;
using Carbon.Combat.Statuses;
using Carbon.Contracts.Social;
using Carbon.Progression.Characters;
using Carbon.Simulation.ECS;
using Carbon.Simulation.ECS.Components;
using Carbon.Simulation.Networking;
using Carbon.Simulation.World;
using System;
using System.Numerics;
using Carbon.Application.World.Needs;
using Carbon.Application.World.Mounts;
using Carbon.Application.World.War;

namespace Carbon.Application.World.Bouts;

/// <summary>Bouts (ADR-084, ADR-097): the damage between two fighters, their defeat, and the duel invitations mirrored in chat.</summary>
internal sealed class BoutService
{
    private readonly WorldSimulation _simulation;
    private readonly CombatService _combat;
    private readonly StatusEffectService _statusEffects;
    private readonly EnchantStrikeHooks _enchantHooks;
    private readonly CharacterProgressionService _progression;
    private readonly DuelService _duels;
    private readonly Func<ISystemNoticeService?> _notices;
    private readonly IWorldClock _clock;
    private readonly CombatService _hits;
    private readonly WarfieldService _war;
    private readonly SurvivalService _meals;
    private readonly MountService _riders;

    public BoutService(
        WorldSimulation simulation,
        CombatService combat,
        StatusEffectService statusEffects,
        EnchantStrikeHooks enchantHooks,
        CharacterProgressionService progression,
        DuelService duels,
        Func<ISystemNoticeService?> notices,
        IWorldClock clock,
        CombatService hits,
        WarfieldService war,
        SurvivalService meals,
        MountService riders)
    {
        _simulation = simulation;
        _combat = combat;
        _statusEffects = statusEffects;
        _enchantHooks = enchantHooks;
        _progression = progression;
        _duels = duels;
        _notices = notices;
        _clock = clock;
        _hits = hits;
        _war = war;
        _meals = meals;
        _riders = riders;
    }

    /// <summary>
    /// A fighter's melee swing, skill or projectile reaching the opponent: the rules of a hit on a monster for the
    /// attacker, the opponent's armour and evasion, times <see cref="DuelService.DamageFactor"/>. No wear, experience,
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
        if (attacker.Bout is not { IsFighting: true } || defender.Bout is not { IsFighting: true } || defender.IsProtected(_clock.CurrentTick))
        {
            return false;
        }

        Entity target = defender.Entity;
        if (!_simulation.Entities.HasTransform(target))
        {
            return false;
        }

        Vector2 targetPos = _simulation.Entities.GetTransform(target).Position;
        if (!_combat.HasLineOfSight(attackerPos, targetPos))
        {
            return false;
        }

        if (_statusEffects.TryGetBuffer(attacker.Entity, out StatusEffectBuffer statuses))
        {
            damage *= statuses.DamageDealtMultiplier;
        }

        ulong attackerId = attacker.Session.PlayerNetworkId;
        ulong targetId = defender.Session.PlayerNetworkId;
        if (weaponStrike)
        {
            damage = _enchantHooks.ScaleDamage(attacker, target, targetId, damage);
        }

        HealthComponent hp = _simulation.Entities.GetHealth(target);
        float dealt = _progression.ResolveIncomingDamage(
            defender, damage, kind, _progression.Config.GetEquivalentStage(attacker.Power), out bool avoided);
        if (avoided)
        {
            _hits.QueueCombatHit(targetPos, attackerId, targetId, 0f, hp.Current, false, false);
            return false;
        }

        dealt *= DuelService.DamageFactor;
        float remaining = hp.Current - dealt;
        bool finishing = remaining < 1f;
        remaining = finishing ? 1f : remaining;

        _simulation.Entities.SetHealth(target, new HealthComponent(remaining, hp.Max));
        _simulation.MarkDirty(target, EntityDirtyMask.Health);
        attacker.LastCombatDamageTick = _clock.CurrentTick;
        defender.LastCombatDamageTick = _clock.CurrentTick;
        defender.IsStatsDirty = true;
        if (weaponStrike)
        {
            _enchantHooks.OnHit(attacker, target, targetId, hp.Current - remaining, killed: false);
        }

        if (!finishing && knockbackSpeed > 0f && _simulation.Entities.HasVelocity(target))
        {
            ref Velocity2D velocity = ref _simulation.Entities.GetVelocity(target);
            velocity.Linear = aimDir * knockbackSpeed;
            _simulation.MarkDirty(target, EntityDirtyMask.Velocity);
        }

        _hits.QueueCombatHit(targetPos, attackerId, targetId, dealt, remaining, isCritical, false);
        if (finishing)
        {
            this.DefeatFighterLocked(defender, byEnemy: true);
        }

        return true;
    }

    /// <summary>ADR-084 D4 and D6 for a damage pulse on a fighter, already applied by the status system.</summary>
    public void SettleBoutPulseLocked(PlayerState state, BoutFighter fighter, in StatusPulseEvent pulse)
    {
        HealthComponent hp = _simulation.Entities.GetHealth(state.Entity);

        // A pulse the opponent's strike caused does the same share as the strike. Scale the pulse itself, not what it
        // removed: that is capped at the health left, so sharing it out would never finish a fighter.
        float applied = pulse.Applied;
        if (pulse.IsDamage && applied > 0f && fighter.IsOpponent(pulse.Caster))
        {
            float before = hp.Current + applied;
            float nominal = pulse.IsPercentMaxHealth ? pulse.TotalMagnitude * hp.Max : pulse.TotalMagnitude;
            float floor = pulse.Lethal ? 0f : MathF.Min(1f, before);
            float after = MathF.Max(floor, before - (nominal * DuelService.DamageFactor));
            applied = before - after;
            hp = new HealthComponent(after, hp.Max);
            _simulation.Entities.SetHealth(state.Entity, hp);
        }

        _hits.QueueCombatHit(
            _simulation.Entities.GetTransform(state.Entity).Position,
            _simulation.TryGetNetworkIdentity(pulse.Caster, out NetworkIdentity caster)
                ? caster.NetworkId
                : state.Session.PlayerNetworkId,
            state.Session.PlayerNetworkId,
            applied,
            MathF.Max(1f, hp.Current),
            false,
            false,
            (ushort)pulse.EffectId,
            pulse.Level);

        // A guild war fighter who already stands down takes no further harm.
        if (hp.Current < 1f && !fighter.IsFighting && fighter is not DuelFighter)
        {
            _simulation.Entities.SetHealth(state.Entity, new HealthComponent(1f, hp.Max));
        }
        else if (hp.Current <= 0f)
        {
            this.DefeatFighterLocked(state, byEnemy: fighter.IsOpponent(pulse.Caster));
        }
    }

    /// <summary>A fighter was brought down: a duel is lost, a guild war fighter goes down for a while.</summary>
    public void DefeatFighterLocked(PlayerState state, bool byEnemy)
    {
        if (state.Bout is DuelFighter)
        {
            _duels.DefeatLocked(state);
        }
        else
        {
            _war.DownLocked(state, byEnemy);
        }
    }

    /// <summary>A fighter stands up and drops any meal, cast and pickup: a duel allows neither consumables, fishing nor loot.</summary>
    public void OnDuelStartedLocked(PlayerState state)
    {
        _meals.InterruptMealOnDamageLocked(state);
        state.PendingPickupLootId = 0UL;
        state.HasPendingAttack = false;
        _riders.UnsaddleForDuelLocked(state);
    }

    // ADR-084 D1: like a trade request, an invitation also lands in chat as an Accept/Decline line.
    public void MirrorDuelInvitesInChat()
    {
        ISystemNoticeService? notices = _notices();
        while (_duels.TakeChatOffer(out DuelService.ChatOffer offer))
        {
            if (notices is null)
            {
                continue;
            }

            ulong target = offer.TargetConnectionId;
            ulong requester = offer.RequesterNetworkId;
            _ = notices.Offer(
                target,
                SystemNoticeKind.DuelInvite,
                TimeSpan.FromSeconds(DuelService.InviteSeconds),
                accept => _ = _duels.SubmitDuelCommandAsync(
                    target,
                    accept ? Carbon.Contracts.Entities.DuelAction.Accept : Carbon.Contracts.Entities.DuelAction.Decline,
                    requester).AsTask(),
                offer.RequesterName);
        }
    }
}
