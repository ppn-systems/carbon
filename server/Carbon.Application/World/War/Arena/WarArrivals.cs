// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Collections.Generic;
using Carbon.Abstractions.Persistence.Identity;
using Carbon.Application.World.Players;
using Carbon.Application.World.War.Matches;

namespace Carbon.Application.World.War.Arena;

/// <summary>Who is on the way into the battlefield world, with the record they left with. Only used under its lock.</summary>
internal sealed class WarArrivals
{
    private readonly Dictionary<Guid, (CharacterRecord Home, uint MatchId)> _arrivals = new();

    /// <summary>The next entry of <paramref name="home"/>'s character is a fighter of that war.</summary>
    public void Expect(CharacterRecord home, uint matchId) => _arrivals[home.Id] = (home, matchId);

    /// <summary>A character will not come.</summary>
    public void Forget(Guid characterId) => _ = _arrivals.Remove(characterId);

    /// <summary>A player entered: hands an expected one to their war.</summary>
    public void AttachLocked(PlayerState state, GuildWarFighters fighters)
    {
        if (_arrivals.Remove(state.SourceCharacter.Id, out (CharacterRecord Home, uint MatchId) arrival))
        {
            fighters.EnterLocked(state, arrival.Home, arrival.MatchId);
        }
    }
}
