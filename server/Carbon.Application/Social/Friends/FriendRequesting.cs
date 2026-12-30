// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Threading.Tasks;
using Carbon.Application.Social.State;
using Carbon.Application.World.Core.Text;
using Carbon.Contracts.Social.Chat;
using Carbon.Contracts.Social.Notices;
using Carbon.Social.Friends;

namespace Carbon.Application.Social.Friends;

/// <summary>One player asks another to be friends.</summary>
internal sealed class FriendRequesting(
    SocialState state, SocialRules rules, FriendLists lists, SocialOffers offers, FriendAnswering answering, TimeProvider time)
{
    public async ValueTask RequestAsync(ulong connectionId, string targetName)
    {
        if (!ChatTextSanitizer.TryCleanName(targetName, ChatLimits.MaxNameLength, out string name))
        {
            await state.RefuseAsync(connectionId, SystemNoticeKind.PlayerNotFound, SocialState.ShortName(targetName)).ConfigureAwait(false);
        }
        else if (await lists.HasListAsync(connectionId).ConfigureAwait(false))
        {
            await this.OfferAsync(connectionId, name).ConfigureAwait(false);
        }
    }

    private ValueTask OfferAsync(ulong connectionId, string name)
    {
        SocialMember me;
        SocialMember target;
        lock (state.Gate)
        {
            if (!state.ByConnection.TryGetValue(connectionId, out SocialMember? sender))
            {
                return ValueTask.CompletedTask;
            }

            if (!sender.FriendsLoaded)
            {
                return state.RefuseAsync(connectionId, SystemNoticeKind.FriendsUnavailable);
            }

            me = sender;
            if (string.Equals(name, me.Name, StringComparison.OrdinalIgnoreCase))
            {
                return state.RefuseAsync(connectionId, SystemNoticeKind.MessageRejected);
            }

            if (!state.ByName.TryGetValue(name, out SocialMember? found))
            {
                return state.RefuseAsync(connectionId, SystemNoticeKind.PlayerNotFound, name);
            }

            if (!found.FriendsLoaded)
            {
                return state.RefuseAsync(connectionId, SystemNoticeKind.FriendsUnavailable);
            }

            target = found;
            switch (Friendship.Judge(me.Friends.ContainsKey(target.CharacterId), me.Friends.Count, target.Friends.Count))
            {
                case FriendshipRefusal.AlreadyFriends:
                    return state.RefuseAsync(connectionId, SystemNoticeKind.AlreadyFriends, target.Name);
                case FriendshipRefusal.RequesterListFull:
                    return state.RefuseAsync(connectionId, SystemNoticeKind.FriendListFull, me.Name);
                case FriendshipRefusal.TargetListFull:
                    return state.RefuseAsync(connectionId, SystemNoticeKind.FriendListFull, target.Name);
                case FriendshipRefusal.None:
                default:
                    break;
            }

            if (!me.Requests.TryTake(time.GetUtcNow(), rules.MaxRequests, rules.RequestWindowSeconds))
            {
                return state.RefuseAsync(connectionId, SystemNoticeKind.TooManyRequests);
            }
        }

        FriendInvitation invitation = new(
            me.CharacterId, me.Name, target.CharacterId, time.GetUtcNow() + TimeSpan.FromSeconds(rules.OfferLifetimeSeconds));
        if (!offers.IsHidden(target.ConnectionId, me.Name))
        {
            answering.Offer(target.ConnectionId, invitation);
        }

        state.Notices.Notify(connectionId, SystemNoticeKind.FriendRequestSent, target.Name);
        return ValueTask.CompletedTask;
    }
}
