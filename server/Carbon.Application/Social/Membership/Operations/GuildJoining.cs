// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Collections.Generic;
using Carbon.Application.Social.Guilds;
using Carbon.Application.Social.State;
using Carbon.Contracts.Social.Guilds;
using Carbon.Social.Guilds;

namespace Carbon.Application.Social.Membership.Operations;

/// <summary>
/// A player takes a seat, whether they accepted an invitation or their application was accepted. Needs the social gate.
/// </summary>
internal sealed class GuildJoining(SocialState state, GuildRegistry registry, GuildMessages messages, TimeProvider time)
{
    public bool IsBoundLocked(Guid characterId) => registry.IsBoundLocked(characterId);

    /// <summary>Seats a player who is not bound to a guild; <see langword="null"/> when the guild has no seat left.</summary>
    public GuildJoined? TryJoinLocked(Guild guild, Guid characterId, ShownCharacter joiner)
    {
        HashSet<Guid> touched = [];
        GuildMember recruit = new(
            characterId, joiner.Name, GuildRank.Member, joiner.Power, joiner.ClassId, joiner.LastOnlineUnixSeconds, time.GetUtcNow().ToUnixTimeSeconds());
        if (registry.JoinLocked(guild, recruit, touched) != GuildRefusal.None)
        {
            return null;
        }

        List<ulong> members = [];
        messages.CollectOnlineMembersLocked(guild, members);
        return new GuildJoined(joiner.Name, members, [.. state.ByConnection.Keys], touched);
    }
}
