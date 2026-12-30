// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Collections.Generic;
using Carbon.Abstractions.Social.Guilds;
using Carbon.Application.World.Core.Time;
using Carbon.Combat.War;
using Carbon.Maps.War;

namespace Carbon.Application.World.War.Matches;

/// <summary>
/// The wars this world hosts, ended ones with fighters still on the field included. Only used under the war world's lock.
/// </summary>
/// <param name="ticks">A declared war starts its deadline here.</param>
internal sealed class GuildWarMatches(WorldTicks ticks)
{
    private readonly List<GuildWarMatch> _matches = new(WarfieldLayout.ArenaCount);
    private uint _nextId;

    /// <summary>Gets the number of wars.</summary>
    public int Count => _matches.Count;

    /// <summary>Gets a war; walk backwards when wars are removed on the way.</summary>
    public GuildWarMatch this[int index] => _matches[index];

    /// <summary>Declares a war between two guilds.</summary>
    public GuildWarMatch Declare(in GuildWarGuild challenger, in GuildWarGuild challenged)
    {
        GuildWar war = new(++_nextId, challenger.GuildId, challenged.GuildId, ticks.Now, ticks.Rate);
        GuildWarMatch match = new(war, challenger, challenged);
        _matches.Add(match);
        return match;
    }

    /// <summary>Drops a war that is over.</summary>
    public void Remove(GuildWarMatch match) => _ = _matches.Remove(match);

    /// <summary>Gets the war with an id, or <see langword="null"/>.</summary>
    public GuildWarMatch? Find(uint id)
    {
        for (int i = 0; i < _matches.Count; i++)
        {
            if (_matches[i].War.Id == id)
            {
                return _matches[i];
            }
        }

        return null;
    }

    /// <summary>Gets the open war of a guild, or <see langword="null"/>.</summary>
    public GuildWarMatch? OpenOf(Guid guildId)
    {
        for (int i = 0; i < _matches.Count; i++)
        {
            if (_matches[i].War.IsOpenFor(guildId))
            {
                return _matches[i];
            }
        }

        return null;
    }

    /// <summary>Gets an arena no war has taken, or -1.</summary>
    public int FreeArena()
    {
        ulong taken = 0UL;
        for (int i = 0; i < _matches.Count; i++)
        {
            if (_matches[i].War.Arena >= 0)
            {
                taken |= 1UL << _matches[i].War.Arena;
            }
        }

        return GuildWarRules.FreeArena(taken, WarfieldLayout.ArenaCount);
    }
}
