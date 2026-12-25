// Copyright (c) 2026 PPN Systems. All rights reserved.

using System.Collections.Generic;
using Carbon.Application.World.Players;
using Carbon.Application.World.StatusEffects;
using Carbon.Combat.Statuses;

namespace Carbon.Application.World.Actions;

/// <summary>Swings the attacks the players asked for. Call under the world lock.</summary>
internal sealed class PlayerAttackStep(PlayerRegistry players, StatusEffectService statusEffects, PlayerActionService actions)
{
    /// <summary>Serves every pending attack.</summary>
    public void StepLocked()
    {
        foreach (KeyValuePair<ulong, PlayerState> pair in players)
        {
            PlayerState state = pair.Value;
            if (state.HasPendingAttack)
            {
                // ADR-029 D5: a stunned player's attack input is dropped. One that came just before the swing cooldown
                // ends stays for the tick it ends on.
                state.HasPendingAttack = !(statusEffects.TryGetBuffer(state.Entity, out StatusEffectBuffer held) && held.IsStunned) &&
                    actions.Attack(state);
            }
        }
    }
}
