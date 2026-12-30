// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Collections.Generic;
using Carbon.Abstractions.Social.Guilds;
using Carbon.Application.World.Core.Time;
using Carbon.Application.World.War.Matches;
using Carbon.Combat.War;
using Carbon.Contracts.Social.GuildWars;

namespace Carbon.Application.World.War.Diplomacy;

/// <summary>
/// The challenge of a war: declaring it, the answer, taking it back and running out. Only used under the war world's
/// lock. Answers why not; the refusal is told by whoever asked.
/// </summary>
/// <param name="matches">The wars of this world.</param>
/// <param name="roster">The guilds and who of them is online.</param>
/// <param name="offers">Raises the lines to answer.</param>
/// <param name="telling">Tells what changed.</param>
/// <param name="ending">Ends a challenge that comes to nothing.</param>
/// <param name="time">The pause of a pair runs on it.</param>
/// <param name="ticks">The current tick.</param>
internal sealed class GuildWarDiplomacy(
    GuildWarMatches matches, IGuildWarRoster roster, GuildWarOffers offers, GuildWarTelling telling, GuildWarEnding ending,
    TimeProvider time, WorldTicks ticks)
{
    private readonly GuildWarPauses _pauses = new();
    private readonly List<GuildWarMember> _online = new(64);

    /// <summary>Declares a war on the guild with a tag.</summary>
    public GuildWarResult Challenge(in GuildWarMember member, string targetTag)
    {
        if (!roster.TryGetGuild(member.GuildId, out GuildWarGuild own) ||
            !roster.TryGetGuildByTag(targetTag, out GuildWarGuild target) || target.GuildId == own.GuildId)
        {
            return GuildWarResult.NotFound;
        }

        if (matches.OpenOf(target.GuildId) is not null || _pauses.Holds(own.GuildId, target.GuildId, time.GetUtcNow()))
        {
            return GuildWarResult.Busy;
        }

        _online.Clear();
        roster.CollectOnline(target.GuildId, _online);
        if (_online.Count == 0)
        {
            return GuildWarResult.OpponentOffline;
        }

        GuildWarMatch match = matches.Declare(own, target);
        offers.Challenge(_online, own);
        telling.Send(match);
        return GuildWarResult.None;
    }

    /// <summary>The challenged guild says yes: the war takes an arena and both guilds may sign up.</summary>
    public GuildWarResult Accept(ulong connectionId, GuildWarMatch match)
    {
        // An open challenge holds no arena, or a few unanswered ones would block every war.
        if (!match.War.Accept(matches.FreeArena(), ticks.Now))
        {
            // The challenge stays open; the answer used up the chat line, so it is offered again.
            offers.Challenge(connectionId, match.Sides[0].Guild);
            return GuildWarResult.NoArena;
        }

        offers.SignUp(match);
        telling.Send(match);
        return GuildWarResult.None;
    }

    /// <summary>The challenged guild says no.</summary>
    public GuildWarResult Decline(GuildWarMatch match)
    {
        if (match.War.Decline(ticks.Now))
        {
            this.CameToNothing(match);
        }

        return GuildWarResult.None;
    }

    /// <summary>The challengers take their challenge back.</summary>
    public GuildWarResult Withdraw(GuildWarMatch match)
    {
        if (match.War.Withdraw(ticks.Now))
        {
            this.CameToNothing(match);
        }

        return GuildWarResult.None;
    }

    /// <summary>Ends a challenge nobody answered in time.</summary>
    public void Expire(GuildWarMatch match)
    {
        if (match.War.Expire(ticks.Now))
        {
            this.CameToNothing(match);
        }
    }

    private void CameToNothing(GuildWarMatch match)
    {
        ending.Conclude(match);
        _pauses.Begin(match.War.GuildId(0), match.War.GuildId(1), time.GetUtcNow());
    }
}
