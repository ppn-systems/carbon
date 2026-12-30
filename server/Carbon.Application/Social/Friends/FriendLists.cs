// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Collections.Generic;
using System.Threading.Tasks;
using Carbon.Abstractions.Social.Friends;
using Carbon.Application.Persistence;
using Carbon.Application.Social.State;
using Carbon.Contracts.Social.Notices;
using Carbon.Progression.Achievements;

namespace Carbon.Application.Social.Friends;

/// <summary>
/// The friend list of each online player: read when they enter, read again while the store fails, and announced to
/// their friends once it is known (ADR-060).
/// </summary>
internal sealed class FriendLists(SocialState state, FriendshipLedger ledger, FriendMessages messages, TimeProvider time)
{
    public async Task<bool> ReadAsync(SocialMember member)
    {
        lock (state.Gate)
        {
            if (member.FriendsLoaded || member.FriendsReading || !state.IsCurrentLocked(member))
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
                if (!state.IsCurrentLocked(member))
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

    /// <summary>
    /// Gets whether the list of an online sender can be judged by: one that could not be read before is read now, and
    /// while it cannot be, the sender is told and nothing is judged.
    /// </summary>
    public ValueTask<bool> HasListAsync(ulong connectionId)
    {
        SocialMember? member;
        lock (state.Gate)
        {
            _ = state.ByConnection.TryGetValue(connectionId, out member);
        }

        return member is null ? ValueTask.FromResult(false) : this.ReadyOrSaySoAsync(member);
    }

    public async Task RetryAsync(SocialMember member)
    {
        while (true)
        {
            await Task.Delay(StoreRetry.Pause, time).ConfigureAwait(false);
            lock (state.Gate)
            {
                if (member.FriendsLoaded || !state.IsCurrentLocked(member))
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

    public void Announce(SocialMember member)
    {
        List<ulong> friendsOnline;
        FriendListView view;
        uint count;
        lock (state.Gate)
        {
            if (!state.IsCurrentLocked(member))
            {
                return;
            }

            view = messages.BuildLocked(member);
            count = (uint)member.Friends.Count;
            friendsOnline = messages.UpdateCopiesLocked(
                member, copy => copy with { Power = member.Power, ClassId = member.ClassId, LastOnlineUnixSeconds = 0L });
        }

        // ADR-108 D2: friends the character already has count, without a notice.
        state.Achievements?.Seed(member.CharacterId, AchievementCounter.Friends, count);
        messages.SendList(member.ConnectionId, view);
        messages.SendPresence(friendsOnline, member.Name, online: true, member.Power, member.ClassId, 0L);
    }

    private async ValueTask<bool> ReadyOrSaySoAsync(SocialMember member)
    {
        if (await this.IsReadyAsync(member).ConfigureAwait(false))
        {
            return true;
        }

        state.Notices.Notify(member.ConnectionId, SystemNoticeKind.FriendsUnavailable);
        return false;
    }

    private async ValueTask<bool> IsReadyAsync(SocialMember member)
    {
        lock (state.Gate)
        {
            if (member.FriendsLoaded)
            {
                return true;
            }
        }

        if (await this.ReadAsync(member).ConfigureAwait(false))
        {
            this.Announce(member);
            return true;
        }

        // Another read may have brought it meanwhile; that one announces it.
        lock (state.Gate)
        {
            return member.FriendsLoaded;
        }
    }
}
