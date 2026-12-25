// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using Carbon.Application.World.Combat;
using Carbon.Application.World.Creative;
using Carbon.Application.World.Progression;

namespace Carbon.Application.World.Players;

/// <summary>What went on while the character was away: training, the game mode and the cooldowns. Under the world lock.</summary>
internal sealed class PlayerRestore(
    CharacterProgressionService progression,
    CreativeModeService creative,
    AbilityCooldowns cooldowns,
    CooldownLedger cooldownLedger,
    TimeProvider time,
    ushort tickRate)
{
    /// <summary>Catches the player up.</summary>
    /// <returns>Whether a skill training finished in the meantime.</returns>
    public bool RestoreLocked(ulong connectionId, PlayerState state)
    {
        bool completedTraining = progression.TickSkillTraining(state, time.GetUtcNow().ToUnixTimeMilliseconds());
        creative.EnforceEntryGameModeLocked(connectionId, state);
        cooldowns.Restore(cooldownLedger, state.SourceCharacter.Id, state.Entity, tickRate, time.GetUtcNow());
        state.IsStatsDirty = true;
        return completedTraining;
    }
}
