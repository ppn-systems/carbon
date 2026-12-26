// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using Carbon.Application.World.Combat;
using Carbon.Application.World.Players;
using Carbon.Combat.Attacks;
using Carbon.Contracts.Entities;
using Carbon.Items.Containers;

namespace Carbon.Application.World.Actions;

/// <summary>
/// What a player's main button does, and the one place that says in which order it is refused: a skill, or else what the
/// item in the hand is for. Runs inside the world tick lock.
/// </summary>
internal sealed class PrimaryAction(
    BodyState body,
    HandSlot hand,
    ConsumableUseService consumables,
    PlayerRousing rousing,
    AbilityCooldowns cooldowns,
    SwingButton swing,
    SkillCastService skills)
{
    private readonly BodyState _body = body ?? throw new ArgumentNullException(nameof(body));
    private readonly HandSlot _hand = hand ?? throw new ArgumentNullException(nameof(hand));
    private readonly ConsumableUseService _consumables = consumables ?? throw new ArgumentNullException(nameof(consumables));
    private readonly PlayerRousing _rousing = rousing ?? throw new ArgumentNullException(nameof(rousing));
    private readonly AbilityCooldowns _cooldowns = cooldowns ?? throw new ArgumentNullException(nameof(cooldowns));
    private readonly SwingButton _swing = swing ?? throw new ArgumentNullException(nameof(swing));
    private readonly SkillCastService _skills = skills ?? throw new ArgumentNullException(nameof(skills));

    /// <summary>
    /// Carries out the pending attack input. Returns <see langword="true"/> when it has to stay pending: it came within
    /// <see cref="AttackInputBuffer.Seconds"/> of the end of the swing cooldown and lands when that ends.
    /// </summary>
    public bool Press(PlayerState state)
    {
        if (!_body.IsInWorld(state))
        {
            return false;
        }

        // A held input does nothing while it waits, and is dropped when the player changed what they hold.
        if (state.HeldAttackSlot >= 0)
        {
            if (state.HeldAttackSlot != state.Session.SelectedHotbarSlot)
            {
                return false;
            }

            if (!_cooldowns.IsReady(state.Entity, AbilityIds.Attack))
            {
                return true;
            }
        }

        if (AbilityInputEncoding.TryDecodeSkill(state.PendingAttackAbility, out ushort skillId))
        {
            if (!_body.IsCarried(state))
            {
                _skills.Cast(state, skillId);
            }

            return false;
        }

        // ADR-084: nothing acts before the countdown ends.
        if (state.Bout is { IsFighting: false } || !_cooldowns.IsReady(state.Entity, AbilityIds.ActionLock))
        {
            return false;
        }

        _hand.Select(state);
        ItemSlot held = HandSlot.Read(state);

        // Checked after the slot change above: attacking with another item leaves the boat or mount first.
        if (_body.IsCarried(state))
        {
            return false;
        }

        // ADR-084 D7: no consumables in a duel; one in hand does nothing.
        if (state.Bout is not null && _hand.IsBarredFromDuel(in held))
        {
            return false;
        }

        // A town lets nothing through but a firework (ADR-109 D5), whatever the slot holds by now.
        if ((state.PendingAttackFireworkOnly && !_hand.IsFirework(in held)) || _consumables.TryUse(state, in held))
        {
            return false;
        }

        // Attacking, harvesting or building stands a resting player up (eating does not), and gives up protection (ADR-124 D3).
        _rousing.Rouse(state);
        return _swing.Press(state, in held);
    }
}
