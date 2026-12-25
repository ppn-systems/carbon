// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using Carbon.Contracts.Social;
using Carbon.Social.Guilds;

namespace Carbon.Application.Social;

/// <summary>Lets a member ask something of their guild, or tells them why they may not. Needs the service's gate.</summary>
internal sealed class GuildActorGate(SocialState state, GuildRegistry registry)
{
    private readonly SocialState _state = state;
    private readonly GuildRegistry _registry = registry;

    /// <summary>
    /// Finds the online member behind a connection, their guild and whether <paramref name="may"/> allows their rank (given
    /// the member count), and tells them why not.
    /// </summary>
    public bool TryGetActorLocked(ulong connectionId, Func<GuildRank, int, bool> may, out GuildActor actor)
    {
        actor = default;
        if (!_state.ByConnection.TryGetValue(connectionId, out SocialMember? me))
        {
            return false;
        }

        if (!_registry.TryGetGuildOfLocked(me.CharacterId, out Guild guild))
        {
            _state.Notices.Notify(connectionId, SystemNoticeKind.NotInGuild);
            return false;
        }

        if (!may(guild.RankOf(me.CharacterId), guild.Members.Count))
        {
            _state.Notices.Notify(connectionId, SystemNoticeKind.GuildPermissionDenied);
            return false;
        }

        actor = new GuildActor(me, guild);
        return true;
    }
}
