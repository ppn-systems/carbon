// Copyright (c) 2026 PPN Systems. All rights reserved.

using Carbon.Application.World.Duels;
using Carbon.Application.World.Hosting;
using Carbon.Application.World.Persistence;
using Carbon.Application.World.Players;
using Carbon.Contracts.Common;
using Carbon.Contracts.Maps;

namespace Carbon.Application.World.FastTravel;

/// <summary>
/// Whether a player may leave one world on a journey. The journeys by hand ask <see cref="Barrier"/> (ADR-187); every other
/// transfer asks only <see cref="IsRecordHeld"/> and keeps its own guards at the removal.
/// Call under the world lock.
/// </summary>
internal sealed class TravelRules(
    CharacterSaveHolds holds, IWorldClock clock, ushort tickRate, bool isWarWorld, TravelWeariness weariness)
{
    /// <summary>
    /// Gets whether the player's record stays in this world whatever the journey, an operator's too: a commit holds it
    /// (ADR-085) or another world still owes its save.
    /// </summary>
    public bool IsRecordHeld(PlayerState state) =>
        holds.IsHeldOrOwedElsewhere(state.SourceCharacter.Id);

    /// <summary>
    /// Says what stands in the way of a journey of the kind: the held record, death, a duel or a war, combat (D3), and for
    /// stone and scroll the wait (D4), with the time it still lasts.
    /// </summary>
    public JourneyStop Barrier(PlayerState state, JourneyKind kind, out uint waitMilliseconds)
    {
        waitMilliseconds = 0U;
        if (this.IsRecordHeld(state) || isWarWorld || (state.Bout is not null && state.Bout is not DuelFighter))
        {
            return JourneyStop.Unavailable;
        }

        if (state.IsDead)
        {
            return JourneyStop.Died;
        }

        if (state.Bout is DuelFighter)
        {
            return JourneyStop.Duel;
        }

        if (state.IsInCombat(clock.CurrentTick, tickRate))
        {
            return JourneyStop.InCombat;
        }

        waitMilliseconds = kind == JourneyKind.Balloon ? 0U : weariness.RemainingMilliseconds(state);
        return waitMilliseconds == 0U ? JourneyStop.None : JourneyStop.Weary;
    }

    /// <summary>Gets whether the player may set out by a recall scroll or a waystone now.</summary>
    /// <returns>
    /// <see cref="OpStatus.Ok"/>; <see cref="OpStatus.Conflict"/> while the record is held; <see cref="OpStatus.Forbidden"/>
    /// for anything else in the way.
    /// </returns>
    public OpStatus Check(PlayerState state, WorldTransferPurpose purpose)
    {
        if (this.IsRecordHeld(state))
        {
            return OpStatus.Conflict;
        }

        JourneyKind kind = purpose == WorldTransferPurpose.Recall ? JourneyKind.Recall : JourneyKind.Waystone;
        return this.Barrier(state, kind, out _) == JourneyStop.None ? OpStatus.Ok : OpStatus.Forbidden;
    }
}
