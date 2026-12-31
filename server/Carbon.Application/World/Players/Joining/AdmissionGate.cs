// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Collections.Generic;
using Carbon.Abstractions.Persistence.Identity;
using Carbon.Application.World.Arenas;
using Carbon.Application.World.Players.Departure;

namespace Carbon.Application.World.Players.Joining;

/// <summary>Who may not come in yet, and who has to go so that someone can. Call under the world lock.</summary>
internal sealed class AdmissionGate(
    PlayerRegistry players,
    DepartureRecord record,
    PlayerDepartureService departure,
    ArenaWayHome wayHome)
{
    /// <summary>
    /// Gets whether a newer record of the character waits here to be saved: a commit may have put goods into it since the
    /// caller read it (ADR-103 D9), which gives it a later time. A character still playing here has none to lose.
    /// </summary>
    public bool IsOutdatedLocked(CharacterRecord given)
    {
        foreach (KeyValuePair<ulong, PlayerState> pair in players.Everyone)
        {
            if (pair.Value.SourceCharacter.Id == given.Id)
            {
                return false;
            }
        }

        return record.TryGetPendingLocked(players.Everyone.Values, given.Id, out CharacterRecord? waiting) && waiting is not null &&
            waiting.UpdatedAtUtc > given.UpdatedAtUtc;
    }

    /// <summary>Ends whatever the connection still plays here.</summary>
    public void ClearConnectionLocked(ulong connectionId)
    {
        if (players.ContainsConnection(connectionId))
        {
            _ = departure.RemoveLocked(connectionId);
        }

        wayHome.Forget(connectionId);
    }

    /// <summary>Anti-duplication guard: ends another session of the same character.</summary>
    public void EvictCharacterLocked(Guid characterId)
    {
        ulong duplicate = 0UL;
        foreach (KeyValuePair<ulong, PlayerState> pair in players.Everyone)
        {
            if (pair.Value.SourceCharacter.Id == characterId)
            {
                duplicate = pair.Key;
                break;
            }
        }

        if (duplicate != 0UL)
        {
            _ = departure.RemoveLocked(duplicate);
        }
    }
}
