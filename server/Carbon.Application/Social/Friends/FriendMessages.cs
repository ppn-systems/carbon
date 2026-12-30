// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Collections.Generic;
using System.Runtime.InteropServices;
using Carbon.Abstractions.Social;
using Carbon.Abstractions.Social.Friends;
using Carbon.Application.Social.State;
using Carbon.Contracts.Common.Characters;
using Carbon.Contracts.Social.Friends;

namespace Carbon.Application.Social.Friends;

/// <summary>
/// What players are told about their friends (ADR-060 D3): the list, who is online, and the copy of a friend each
/// online player keeps. The <c>Locked</c> methods need the social gate; the <c>Send</c> methods run outside it.
/// </summary>
internal sealed class FriendMessages(SocialState state, ISocialOutboundSink sink, ShownCharacters shown)
{
    public FriendListView BuildLocked(SocialMember member)
    {
        FriendWire[] friends = new FriendWire[member.Friends.Count];
        int i = 0;
        foreach (KeyValuePair<Guid, FriendRecord> friend in member.Friends)
        {
            FriendRecord stored = friend.Value;
            ShownCharacter seen = shown.ShownLocked(friend.Key, stored.FriendName, stored.Power, stored.ClassId, stored.LastOnlineUnixSeconds);
            friends[i++] = ToWire(stored.FriendName, seen.Online, seen.Power, seen.ClassId, seen.LastOnlineUnixSeconds);
        }

        return new FriendListView(friends);
    }

    /// <summary>Changes what the online friends of <paramref name="member"/> keep of them, and returns who those friends are.</summary>
    public List<ulong> UpdateCopiesLocked(SocialMember member, Func<FriendRecord, FriendRecord> change)
    {
        List<ulong> friendsOnline = [];
        foreach (Guid friendId in member.Friends.Keys)
        {
            if (state.ById.TryGetValue(friendId, out SocialMember? friend) &&
                friend.Friends.TryGetValue(member.CharacterId, out FriendRecord? copy))
            {
                friend.Friends[member.CharacterId] = change(copy);
                friendsOnline.Add(friend.ConnectionId);
            }
        }

        return friendsOnline;
    }

    public void SendList(ulong connectionId, FriendListView view) => sink.SendFriendListChangedEvent(connectionId, view);

    public void SendPresence(List<ulong> friends, string name, bool online, ulong power, byte classId, long lastOnlineUnixSeconds)
    {
        if (friends.Count > 0)
        {
            sink.SendFriendPresenceChangedEvent(CollectionsMarshal.AsSpan(friends), ToWire(name, online, power, classId, lastOnlineUnixSeconds));
        }
    }

    private static FriendWire ToWire(string name, bool online, ulong power, byte classId, long lastOnlineUnixSeconds) => new()
    {
        Name = name,
        IsOnline = online,
        Power = power,
        ClassId = (HeroArchetypeClass)classId,
        LastOnlineAtUnixMs = lastOnlineUnixSeconds * 1000L,
    };
}
