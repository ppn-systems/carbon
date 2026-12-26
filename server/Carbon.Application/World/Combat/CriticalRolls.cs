// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using Carbon.Primitives.Random;
using Carbon.Progression.Skills;
using Carbon.Application.World.Hosting;
using Carbon.Application.World.Players;
using Carbon.Application.World.Progression;

namespace Carbon.Application.World.Combat;

/// <summary>
/// Rolls whether a player's blow or shot is critical. Each roll takes the player's next running number and the secret
/// key of the tick (ADR-026), so the order of the rolls is part of what happens. Called only under the world lock.
/// </summary>
internal sealed class CriticalRolls(IWorldClock clock, IGameplayEntropy entropy, CharacterProgressionService progression)
{
    private readonly IWorldClock _clock = clock ?? throw new ArgumentNullException(nameof(clock));
    private readonly IGameplayEntropy _entropy = entropy ?? throw new ArgumentNullException(nameof(entropy));
    private readonly CharacterProgressionService _progression = progression ?? throw new ArgumentNullException(nameof(progression));

    /// <summary>Rolls with the player's chance, which is already capped; <paramref name="bonus"/> comes on top of the cap.</summary>
    public bool Roll(PlayerState state, float bonus = 0f) =>
        this.RollAt(state, Math.Clamp(state.Stats.CritChance + bonus, 0f, 1f));

    /// <summary>Rolls a melee blow: the chance and the weapon's mastery together, under the cap.</summary>
    public bool RollMelee(PlayerState state, MeleeMasteryBonus mastery) =>
        this.RollAt(state, mastery.TotalCritChance(state.Stats.CritChance, _progression.Config.Caps.CritChance));

    private bool RollAt(PlayerState state, float chance)
    {
        ulong tick = _clock.CurrentTick;
        return CombatService.RollCriticalHit(chance, _entropy.KeyAt(tick), tick, state.Session.PlayerNetworkId, ++state.CombatRollNonce);
    }
}
