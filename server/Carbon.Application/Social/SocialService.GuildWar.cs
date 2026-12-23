// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Collections.Generic;
using Carbon.Abstractions.Social;

namespace Carbon.Application.Social;

/// <content>What the guild war asks of the guilds (ADR-097). Takes only the social gate, never a world.</content>
public sealed partial class SocialService : IGuildWarRoster
{
    /// <inheritdoc/>
    public bool TryGetMember(ulong connectionId, out GuildWarMember member)
    {
        lock (_state.Gate)
        {
            if (_state.ByConnection.TryGetValue(connectionId, out SocialMember? online))
            {
                return this.TryBuildMemberLocked(online, out member);
            }
        }

        member = default;
        return false;
    }

    /// <inheritdoc/>
    public bool TryGetMemberByCharacter(Guid characterId, out GuildWarMember member)
    {
        lock (_state.Gate)
        {
            if (_state.ById.TryGetValue(characterId, out SocialMember? online))
            {
                return this.TryBuildMemberLocked(online, out member);
            }
        }

        member = default;
        return false;
    }

    /// <inheritdoc/>
    public bool TryGetGuild(Guid guildId, out GuildWarGuild guild)
    {
        lock (_state.Gate)
        {
            if (_state.Guilds.TryGetValue(guildId, out Guild? found))
            {
                guild = new GuildWarGuild(found.Id, found.Name, found.Tag);
                return true;
            }
        }

        guild = default;
        return false;
    }

    /// <inheritdoc/>
    public bool TryGetGuildByTag(string tag, out GuildWarGuild guild)
    {
        lock (_state.Gate)
        {
            if (!string.IsNullOrWhiteSpace(tag) && _state.GuildByTag.TryGetValue(tag.Trim(), out Guild? found))
            {
                guild = new GuildWarGuild(found.Id, found.Name, found.Tag);
                return true;
            }
        }

        guild = default;
        return false;
    }

    /// <inheritdoc/>
    public void CollectOnline(Guid guildId, List<GuildWarMember> output)
    {
        ArgumentNullException.ThrowIfNull(output);
        lock (_state.Gate)
        {
            if (!_state.Guilds.TryGetValue(guildId, out Guild? guild))
            {
                return;
            }

            for (int i = 0; i < guild.Members.Count; i++)
            {
                if (_state.ById.TryGetValue(guild.Members[i].CharacterId, out SocialMember? online) &&
                    this.TryBuildMemberLocked(online, out GuildWarMember member))
                {
                    output.Add(member);
                }
            }
        }
    }

    /// <inheritdoc/>
    public void AddRenown(Guid guildId, int renown)
    {
        lock (_state.Gate)
        {
            if (_state.Guilds.TryGetValue(guildId, out Guild? guild))
            {
                guild.Renown += renown;
            }
        }
    }

    private bool TryBuildMemberLocked(SocialMember online, out GuildWarMember member)
    {
        if (_state.GuildOf.TryGetValue(online.CharacterId, out Guild? guild))
        {
            int index = guild.IndexOf(online.CharacterId);
            if (index >= 0)
            {
                member = new GuildWarMember(online.CharacterId, online.ConnectionId, guild.Id, guild.Members[index].Rank, guild.Members[index].JoinedUnixSeconds);
                return true;
            }
        }

        member = default;
        return false;
    }
}
