// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using Carbon.Abstractions.Persistence;
using Carbon.Application.World.Bouts;
using Carbon.Application.World.Players;
using Carbon.Application.World.StatusEffects;
using Carbon.Combat.Statuses;
using Carbon.Contracts.Entities;

namespace Carbon.Application.World.Duels;

/// <summary>
/// One side of a duel from the moment it is accepted: the opponent, and the values the player held before the countdown,
/// which the duel puts back and which are the only ones ever saved while it runs (ADR-084 D5).
/// </summary>
internal sealed class DuelFighter(ActiveDuel duel, PlayerState state, PlayerState opponent) : BoutFighter(state)
{
    private ActiveStatusEffect[] _effects = [];

    /// <summary>Gets the duel.</summary>
    public ActiveDuel Duel { get; } = duel;

    /// <summary>Gets the other fighter.</summary>
    public PlayerState Opponent { get; } = opponent;

    /// <inheritdoc/>
    public override bool IsFighting => this.Duel.Phase == DuelPhase.Fighting;

    /// <inheritdoc/>
    public override bool IsImmobile => false;

    /// <inheritdoc/>
    public override uint BoutId => this.Duel.Id;

    /// <inheritdoc/>
    public override int OpponentCount => 1;

    /// <inheritdoc/>
    public override PlayerState OpponentAt(int index) => this.Opponent;

    /// <inheritdoc/>
    public override CharacterRecord ApplyHeld(CharacterRecord record, StatusEffectService statusEffects) => record with
    {
        CurrentHealth = this.Health,
        CurrentMana = this.Mana,
        CurrentStamina = this.Stamina,
        StatusEffects = statusEffects.Serialize(this.Effects),
    };

    /// <summary>Gets the health before the countdown.</summary>
    public float Health { get; private set; }

    /// <summary>Gets the mana before the countdown.</summary>
    public float Mana { get; private set; }

    /// <summary>Gets the stamina before the countdown.</summary>
    public float Stamina { get; private set; }

    /// <summary>Gets whether the player was exhausted before the countdown.</summary>
    public bool Exhausted { get; private set; }

    /// <summary>Gets the last combat tick before the countdown.</summary>
    public ulong LastCombatDamageTick { get; private set; }

    /// <summary>Gets the status effects before the countdown.</summary>
    public ReadOnlySpan<ActiveStatusEffect> Effects => _effects;

    /// <summary>Records the values to put back.</summary>
    public void Hold(float health, ReadOnlySpan<ActiveStatusEffect> effects)
    {
        this.Health = health;
        this.Mana = this.State.CurrentMana;
        this.Stamina = this.State.CurrentStamina;
        this.Exhausted = this.State.Stamina.IsExhausted;
        this.LastCombatDamageTick = this.State.LastCombatDamageTick;
        _effects = effects.ToArray();
    }
}
