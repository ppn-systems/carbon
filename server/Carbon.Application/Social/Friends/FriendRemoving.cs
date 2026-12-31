// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Collections.Generic;
using System.Threading.Tasks;
using Carbon.Abstractions.Social.Friends;
using Carbon.Application.Social.State;
using Carbon.Application.World.Core.Text;
using Carbon.Contracts.Social.Chat;
using Carbon.Contracts.Social.Notices;

namespace Carbon.Application.Social.Friends;

/// <summary>A player ends a friendship; it ends on both sides.</summary>
internal sealed class FriendRemoving(SocialState state, FriendLists lists, FriendMessages messages, FriendshipLedger ledger)
{
    public async ValueTask RemoveAsync(ulong connectionId, string targetName)
    {
        if (!ChatTextSanitizer.TryCleanName(targetName, ChatLimits.MaxNameLength, out string name))
        {
            await state.RefuseAsync(connectionId, SystemNoticeKind.PlayerNotFound, SocialState.ShortName(targetName)).ConfigureAwait(false);
            return;
        }

        if (!await lists.HasListAsync(connectionId).ConfigureAwait(false))
        {
            return;
        }

        string friendName;
        FriendListView myView;
        SocialMember? other;
        FriendListView? otherView = null;
        string myName;
        lock (state.Gate)
        {
            if (!state.ByConnection.TryGetValue(connectionId, out SocialMember? me))
            {
                return;
            }

            if (!me.FriendsLoaded)
            {
                state.Notices.Notify(connectionId, SystemNoticeKind.FriendsUnavailable);
                return;
            }

            Guid friendId = Guid.Empty;
            friendName = string.Empty;
            foreach (KeyValuePair<Guid, FriendRecord> friend in me.Friends)
            {
                if (string.Equals(friend.Value.FriendName, name, StringComparison.OrdinalIgnoreCase))
                {
                    friendId = friend.Key;
                    friendName = friend.Value.FriendName;
                    break;
                }
            }

            if (friendId == Guid.Empty)
            {
                state.Notices.Notify(connectionId, SystemNoticeKind.PlayerNotFound, name);
                return;
            }

            myName = me.Name;
            _ = me.Friends.Remove(friendId);
            myView = messages.BuildLocked(me);
            if (state.ById.TryGetValue(friendId, out other) && other.Friends.Remove(me.CharacterId))
            {
                otherView = messages.BuildLocked(other);
            }

            ledger.Remove(me.CharacterId, friendId);
        }

        messages.SendList(connectionId, myView);
        state.Notices.Notify(connectionId, SystemNoticeKind.FriendRemoved, friendName);
        if (other is not null && otherView is not null)
        {
            messages.SendList(other.ConnectionId, otherView);
            state.Notices.Notify(other.ConnectionId, SystemNoticeKind.FriendRemoved, myName);
        }

        await state.DrainSavesAsync().ConfigureAwait(false);
    }
}
