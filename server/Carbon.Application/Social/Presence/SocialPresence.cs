// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Collections.Generic;
using System.Threading.Tasks;
using Carbon.Abstractions.Social.Guilds;
using Carbon.Abstractions.World;
using Carbon.Application.Social.Friends;
using Carbon.Application.Social.Guilds;
using Carbon.Application.Social.Membership;
using Carbon.Application.Social.Membership.Operations;
using Carbon.Application.Social.State;
using Carbon.Social;
using Carbon.Social.Guilds;

namespace Carbon.Application.Social.Presence;

/// <summary>
/// Who is online (ADR-060): entering, leaving and a change of power, and what friends and guilds are told of it.
/// Presence is online/offline only: a zone change is not sent and no location ever leaves the server (owner decision).
/// </summary>
internal sealed class SocialPresence(
    SocialState state,
    GuildRegistry registry,
    FriendLists friendLists,
    FriendMessages friends,
    GuildMessages guilds,
    GuildWelcome welcome,
    TimeProvider time) : IPlayerPresenceObserver
{
    public void OnPlayerEntered(ulong connectionId, Guid characterId, string characterName, ulong networkId, ulong power = 100UL, byte classId = 255)
    {
        ArgumentException.ThrowIfNullOrEmpty(characterName);
        SocialMember member;
        lock (state.Gate)
        {
            if (state.ByConnection.TryGetValue(connectionId, out SocialMember? existing) && existing.CharacterId == characterId)
            {
                // A zone change: not a presence change, and never sent (friends see online/offline only).
                return;
            }
        }

        this.OnPlayerLeft(connectionId);
        lock (state.Gate)
        {
            member = new SocialMember(connectionId, characterId, characterName, CharacterPower.Shown(power), classId);
            state.ByConnection[connectionId] = member;
            state.ById[characterId] = member;
            state.ByName[characterName] = member;
            if (registry.TryGetGuildOfLocked(characterId, out Guild guild))
            {
                guild.Refresh(member.CharacterId, member.Name, member.Power, member.ClassId, 0L);
            }
        }

        _ = this.LoadAndAnnounceAsync(member);
    }

    public void OnPlayerLevelChanged(ulong connectionId, Guid characterId, ulong power)
    {
        ulong safePower = CharacterPower.Shown(power);
        List<ulong> friendsOnline;
        List<(ulong, GuildInfoView)> infos = [];
        string name;
        byte classId;
        lock (state.Gate)
        {
            if (!state.ByConnection.TryGetValue(connectionId, out SocialMember? member) || member.CharacterId != characterId)
            {
                return;
            }

            if (member.Power == safePower)
            {
                return;
            }

            member.Power = safePower;
            name = member.Name;
            classId = member.ClassId;
            friendsOnline = friends.UpdateCopiesLocked(member, copy => copy with { Power = safePower });
            if (registry.TryGetGuildOfLocked(characterId, out Guild guild))
            {
                guild.Refresh(member.CharacterId, member.Name, member.Power, member.ClassId, 0L);
                guilds.CollectGuildInfosLocked(guild, infos);
            }
        }

        friends.SendPresence(friendsOnline, name, online: true, safePower, classId, 0L);
        guilds.SendInfos(infos);
    }

    public void OnPlayerLeft(ulong connectionId)
    {
        List<ulong> friendsOnline;
        List<(ulong, GuildInfoView)> infos = [];
        string name;
        ulong power;
        byte classId;
        long nowUnix = Math.Max(0L, time.GetUtcNow().ToUnixTimeSeconds());
        lock (state.Gate)
        {
            if (!state.ByConnection.Remove(connectionId, out SocialMember? member))
            {
                return;
            }

            // A newer session of the same character may hold the entries already: it stays online, and nothing is announced.
            if (!state.ById.TryGetValue(member.CharacterId, out SocialMember? current) || current != member)
            {
                return;
            }

            _ = state.ById.Remove(member.CharacterId);
            _ = state.ByName.Remove(member.Name);
            name = member.Name;
            power = member.Power;
            classId = member.ClassId;

            friendsOnline = friends.UpdateCopiesLocked(
                member, copy => copy with { Power = member.Power, ClassId = member.ClassId, LastOnlineUnixSeconds = nowUnix });
            if (registry.TryGetGuildOfLocked(member.CharacterId, out Guild guild))
            {
                guild.Refresh(member.CharacterId, member.Name, member.Power, member.ClassId, nowUnix);
                guilds.CollectGuildInfosLocked(guild, infos);
            }
        }

        friends.SendPresence(friendsOnline, name, online: false, power, classId, nowUnix);
        guilds.SendInfos(infos);
    }

    private async Task LoadAndAnnounceAsync(SocialMember member)
    {
        bool hasFriends = await friendLists.ReadAsync(member).ConfigureAwait(false);
        if (!hasFriends)
        {
            _ = friendLists.RetryAsync(member);
        }

        GuildWelcome.Greeting greeting;
        lock (state.Gate)
        {
            if (!state.IsCurrentLocked(member))
            {
                return;
            }

            greeting = welcome.CaptureLocked(member);
        }

        welcome.SeedAchievement(greeting);
        if (hasFriends)
        {
            friendLists.Announce(member);
        }

        welcome.Send(greeting);
    }
}
