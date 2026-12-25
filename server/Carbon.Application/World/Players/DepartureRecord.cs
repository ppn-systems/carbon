// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Collections.Generic;
using Carbon.Abstractions.Persistence;
using Carbon.Application.World.Combat;
using Carbon.Application.World.Needs;
using Carbon.Application.World.Persistence;

namespace Carbon.Application.World.Players;

/// <summary>
/// The record of a player who leaves: the snapshot the save will hold, and who keeps it. This is the fixed point of a
/// departure; what ran before the snapshot stays before it. Call under the world lock.
/// </summary>
internal sealed class DepartureRecord(
    SurvivalService survival,
    AbilityCooldowns cooldowns,
    CooldownLedger cooldownLedger,
    CharacterPersistenceService persistence,
    OwedCharacters owed,
    ushort tickRate,
    TimeProvider time)
{
    /// <summary>Takes the snapshot of a player who is no longer listed.</summary>
    public void SnapshotLocked(PlayerState state)
    {
        // Leaving stands the player up first, so a sleeper's Rested buff is in the record.
        survival.WakeLocked(state);
        cooldowns.Keep(cooldownLedger, state.SourceCharacter.Id, state.Entity, tickRate, time.GetUtcNow());
        persistence.SnapshotOnLeave(state);
        owed.Replace(state.SourceCharacter);
    }

    /// <summary>Gets the record of a character that still waits to be saved here, as it is now.</summary>
    public bool TryGetPendingLocked(
        Dictionary<ulong, PlayerState>.ValueCollection players, Guid characterId, out CharacterRecord? record) =>
        persistence.TryGetPending(players, characterId, out record);

    /// <summary>
    /// The character's newest state now lives in another world. What it gave or got here and is not saved yet is saved
    /// here together with its own record (ADR-103 D9).
    /// </summary>
    public void HandOnLocked(Guid characterId, CharacterRecord? snapshot)
    {
        bool exchanged = persistence.OwesExchange(characterId);
        persistence.DiscardPending(characterId);
        if (snapshot is not null)
        {
            owed.OweUnsaved(snapshot, exchanged);
        }
    }
}
