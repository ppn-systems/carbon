// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Collections.Generic;
using Carbon.Abstractions.Social.Guilds;
using Carbon.Application.Social.Guilds;
using Carbon.Application.Social.State;
using Carbon.Social.Guilds;

namespace Carbon.Application.Social.Membership;

/// <summary>What the guild war asks of the guilds (ADR-097). Takes only the social gate, never a world.</summary>
internal sealed class GuildWarMembers(SocialState state, GuildRegistry registry, GuildSeats seats) : IGuildWarRoster
{
    public bool TryGetMember(ulong connectionId, out GuildWarMember member)
    {
        lock (state.Gate)
        {
            if (seats.TryGetLocked(connectionId, out GuildSeat seat))
            {
                member = Of(seat);
                return true;
            }
        }

        member = default;
        return false;
    }

    public bool TryGetMemberByCharacter(Guid characterId, out GuildWarMember member)
    {
        lock (state.Gate)
        {
            if (state.ById.TryGetValue(characterId, out SocialMember? online) && seats.TryGetLocked(online, out GuildSeat seat))
            {
                member = Of(seat);
                return true;
            }
        }

        member = default;
        return false;
    }

    public bool TryGetGuild(Guid guildId, out GuildWarGuild guild)
    {
        lock (state.Gate)
        {
            if (registry.TryGetLocked(guildId, out Guild found))
            {
                guild = new GuildWarGuild(found.Id, found.Name, found.Tag);
                return true;
            }
        }

        guild = default;
        return false;
    }

    public bool TryGetGuildByTag(string tag, out GuildWarGuild guild)
    {
        lock (state.Gate)
        {
            if (!string.IsNullOrWhiteSpace(tag) && registry.TryGetByTagLocked(tag.Trim(), out Guild found))
            {
                guild = new GuildWarGuild(found.Id, found.Name, found.Tag);
                return true;
            }
        }

        guild = default;
        return false;
    }

    public void CollectOnline(Guid guildId, List<GuildWarMember> output)
    {
        ArgumentNullException.ThrowIfNull(output);
        lock (state.Gate)
        {
            if (!registry.TryGetLocked(guildId, out Guild guild))
            {
                return;
            }

            for (int i = 0; i < guild.Members.Count; i++)
            {
                if (state.ById.TryGetValue(guild.Members[i].CharacterId, out SocialMember? online) &&
                    seats.TryGetLocked(online, out GuildSeat seat))
                {
                    output.Add(Of(seat));
                }
            }
        }
    }

    public void AddRenown(Guid guildId, int renown)
    {
        lock (state.Gate)
        {
            if (registry.TryGetLocked(guildId, out Guild guild))
            {
                guild.AddRenown(renown);
            }
        }
    }

    private static GuildWarMember Of(GuildSeat seat) =>
        new(seat.Member.CharacterId, seat.Member.ConnectionId, seat.Guild.Id, seat.Record.Rank, seat.Record.JoinedUnixSeconds);
}
