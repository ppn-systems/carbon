// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Collections.Generic;
using System.Runtime.InteropServices;
using System.Threading.Tasks;
using Carbon.Abstractions.Social;
using Carbon.Application.Chat;
using Carbon.Application.Persistence;
using Carbon.Progression.Achievements;

namespace Carbon.Application.Social;

/// <summary>
/// The friend lists of the online members (ADR-060): reads them, shows them, and tells friends who arrived. A list that
/// could not be read is not an empty one: it stays unread, is read again at the member's next request or after a pause,
/// and until then nothing is told or counted from it.
/// </summary>
internal sealed class FriendLists(SocialState state, FriendshipLedger ledger, ISocialOutboundSink sink, TimeProvider time)
{
    /// <summary>Reads a member's list unless it is there or being read.</summary>
    /// <returns>Whether this call read it.</returns>
    public async Task<bool> ReadAsync(SocialMember member)
    {
        lock (state.Gate)
        {
            if (member.FriendsLoaded || member.FriendsReading || !this.IsOnlineLocked(member))
            {
                return false;
            }

            member.FriendsReading = true;
        }

        try
        {
            using FriendshipLedger.Read read = ledger.Begin(member.CharacterId);
            IReadOnlyList<FriendRecord> rows = await read.LoadAsync().ConfigureAwait(false);

            // Changes are made under the gate, so none slips in between the merge and the member's list.
            lock (state.Gate)
            {
                if (!this.IsOnlineLocked(member))
                {
                    return false;
                }

                foreach ((Guid friendId, FriendRecord friend) in read.Merge(rows))
                {
                    member.Friends[friendId] = friend;
                }

                member.FriendsLoaded = true;
                return true;
            }
        }
        catch (Exception ex) when (ex is not OutOfMemoryException)
        {
            state.Logger.StoreFailed(ex, "Social", member.CharacterId);
            return false;
        }
        finally
        {
            lock (state.Gate)
            {
                member.FriendsReading = false;
            }
        }
    }

    /// <summary>Gets a member's list ready for a request, reading it now when an earlier read failed.</summary>
    public async ValueTask<bool> IsReadyAsync(SocialMember member)
    {
        lock (state.Gate)
        {
            if (member.FriendsLoaded)
            {
                return true;
            }
        }

        if (!await this.ReadAsync(member).ConfigureAwait(false))
        {
            return false;
        }

        this.Announce(member);
        return true;
    }

    /// <summary>Reads again after each pause until the list is there or the member left.</summary>
    public async Task RetryAsync(SocialMember member)
    {
        while (true)
        {
            await Task.Delay(ChatModerationBook.RetryPause, time).ConfigureAwait(false);
            lock (state.Gate)
            {
                if (member.FriendsLoaded || !this.IsOnlineLocked(member))
                {
                    return;
                }
            }

            if (await this.ReadAsync(member).ConfigureAwait(false))
            {
                this.Announce(member);
                return;
            }
        }
    }

    /// <summary>Sends a member who arrived their list, tells their friends, and counts the friends.</summary>
    public void Announce(SocialMember member)
    {
        List<ulong> friendsOnline = [];
        FriendListView view;
        uint count;
        lock (state.Gate)
        {
            if (!this.IsOnlineLocked(member))
            {
                return;
            }

            view = this.BuildLocked(member);
            count = (uint)member.Friends.Count;
            foreach (Guid friendId in member.Friends.Keys)
            {
                if (state.ById.TryGetValue(friendId, out SocialMember? friend) &&
                    friend.Friends.TryGetValue(member.CharacterId, out FriendRecord? cached))
                {
                    friend.Friends[member.CharacterId] = cached with { Power = member.Power, ClassId = member.ClassId, LastOnlineUnixSeconds = 0L };
                    friendsOnline.Add(friend.ConnectionId);
                }
            }
        }

        // ADR-108 D2: friends the character already has count, without a notice.
        state.Achievements?.Seed(member.CharacterId, AchievementCounter.Friends, count);
        sink.SendFriendList(member.ConnectionId, view);
        if (friendsOnline.Count > 0)
        {
            sink.SendFriendPresence(CollectionsMarshal.AsSpan(friendsOnline), member.Name, online: true, member.Power, member.ClassId, 0L);
        }
    }

    public FriendListView BuildLocked(SocialMember member)
    {
        int count = member.Friends.Count;
        string[] names = new string[count];
        byte[] online = new byte[count];
        ulong[] powers = new ulong[count];
        byte[] classIds = new byte[count];
        long[] lastOnline = new long[count];
        int i = 0;
        foreach (KeyValuePair<Guid, FriendRecord> kvp in member.Friends)
        {
            FriendRecord stored = kvp.Value;
            names[i] = stored.FriendName;
            if (state.ById.TryGetValue(kvp.Key, out SocialMember? live))
            {
                online[i] = 1;
                powers[i] = live.Power;
                classIds[i] = live.ClassId;
                lastOnline[i] = 0L;
            }
            else
            {
                online[i] = 0;
                powers[i] = stored.Power;
                classIds[i] = stored.ClassId;
                lastOnline[i] = stored.LastOnlineUnixSeconds;
            }

            i++;
        }

        return new FriendListView(names, online, powers, classIds, lastOnline);
    }

    private bool IsOnlineLocked(SocialMember member) =>
        state.ByConnection.TryGetValue(member.ConnectionId, out SocialMember? current) && current == member;
}
