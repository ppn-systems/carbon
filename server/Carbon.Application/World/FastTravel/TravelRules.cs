// Copyright (c) 2026 PPN Systems. All rights reserved.

using Carbon.Application.World.Hosting;
using Carbon.Application.World.Persistence;
using Carbon.Application.World.Players;
using Carbon.Contracts.Common;

namespace Carbon.Application.World.FastTravel;

/// <summary>
/// Whether a player may leave one world on a journey. The recall scroll and the waystones ask <see cref="Check"/>; every other
/// transfer asks only <see cref="IsRecordHeld"/> and keeps its own guards at the removal.
/// Call under the world lock.
/// </summary>
internal sealed class TravelRules(CharacterPersistenceService persistence, IWorldClock clock, ushort tickRate, bool isWarWorld)
{
    /// <summary>
    /// Gets whether the player's record stays in this world whatever the journey, an operator's too: a commit holds it
    /// (ADR-085) or another world still owes its save.
    /// </summary>
    public bool IsRecordHeld(PlayerState state) =>
        persistence.IsHeld(state.SourceCharacter.Id) || persistence.IsOwedElsewhere(state.SourceCharacter.Id);

    /// <summary>Gets whether the player may set out by a recall scroll or a waystone now.</summary>
    /// <returns>
    /// <see cref="OpStatus.Ok"/>; <see cref="OpStatus.Conflict"/> while the record is held; <see cref="OpStatus.Forbidden"/>
    /// for the dead, in a duel or a guild war, and at a waystone in combat (ADR-126 D7).
    /// </returns>
    public OpStatus Check(PlayerState state, WorldTransferPurpose purpose)
    {
        if (this.IsRecordHeld(state))
        {
            return OpStatus.Conflict;
        }

        bool barred = state.IsDead || state.Bout is not null || isWarWorld ||
            (purpose == WorldTransferPurpose.Waystone && state.IsInCombat(clock.CurrentTick, tickRate));
        return barred ? OpStatus.Forbidden : OpStatus.Ok;
    }
}
