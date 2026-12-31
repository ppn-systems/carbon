// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using Carbon.Abstractions.Social.Guilds;
using Carbon.Application.World.War.Matches;
using Carbon.Contracts.Social.GuildWars;

namespace Carbon.Application.World.War.Diplomacy;

/// <summary>Signing up to fight and taking the name back. Only used under the war world's lock.</summary>
/// <param name="telling">Tells what changed.</param>
/// <param name="time">The join wait runs on it.</param>
internal sealed class GuildWarSignUps(GuildWarTelling telling, TimeProvider time)
{
    /// <summary>Puts a member on the list of their side.</summary>
    public GuildWarResult SignUp(GuildWarMatch match, int side, in GuildWarMember member)
    {
        if (match.War.SignUps.Add(side, member.CharacterId, member.JoinedUnixSeconds, time.GetUtcNow().ToUnixTimeSeconds(), out GuildWarResult refusal))
        {
            telling.Send(match);
        }

        return refusal;
    }

    /// <summary>Takes a member off the list of their side.</summary>
    public GuildWarResult SignOff(GuildWarMatch match, int side, in GuildWarMember member)
    {
        if (!match.War.SignUps.Withdraw(side, member.CharacterId))
        {
            return GuildWarResult.NotFound;
        }

        telling.Send(match);
        return GuildWarResult.None;
    }
}
