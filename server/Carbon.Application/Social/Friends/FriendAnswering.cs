// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Threading.Tasks;
using Carbon.Abstractions.Social.Friends;
using Carbon.Application.Social.State;
using Carbon.Contracts.Social.Notices;
using Carbon.Progression.Achievements;
using Carbon.Social.Friends;

namespace Carbon.Application.Social.Friends;

/// <summary>The one who was asked to be a friend accepts or declines.</summary>
internal sealed class FriendAnswering(SocialState state, FriendMessages messages, FriendshipLedger ledger, TimeProvider time)
{
    public async Task AnswerAsync(FriendInvitation invitation, bool accept)
    {
        (Guid requesterId, _, Guid targetId, _) = invitation;
        SocialMember requester;
        SocialMember target;
        FriendListView requesterView;
        FriendListView targetView;
        lock (state.Gate)
        {
            if (!state.ById.TryGetValue(targetId, out SocialMember? t))
            {
                return;
            }

            target = t;
            if (!state.ById.TryGetValue(requesterId, out SocialMember? r))
            {
                if (accept)
                {
                    state.Notices.Notify(target.ConnectionId, SystemNoticeKind.OfferExpired);
                }

                return;
            }

            requester = r;
            if (!accept)
            {
                state.Notices.Notify(requester.ConnectionId, SystemNoticeKind.RequestDeclined, target.Name);
                return;
            }

            // Neither an unread list nor its limit can be judged. The client took the buttons away with the answer, so
            // the offer is raised again for the time it has left.
            if (!requester.FriendsLoaded || !target.FriendsLoaded)
            {
                state.Notices.Notify(target.ConnectionId, SystemNoticeKind.FriendsUnavailable);
                this.Offer(target.ConnectionId, invitation);
                return;
            }

            FriendshipRefusal refusal = Friendship.Judge(requester.Friends.ContainsKey(targetId), requester.Friends.Count, target.Friends.Count);
            if (refusal == FriendshipRefusal.AlreadyFriends)
            {
                state.Notices.Notify(target.ConnectionId, SystemNoticeKind.AlreadyFriends, requester.Name);
                return;
            }

            if (refusal != FriendshipRefusal.None)
            {
                SocialMember full = refusal == FriendshipRefusal.RequesterListFull ? requester : target;
                state.Notices.Notify(target.ConnectionId, SystemNoticeKind.FriendListFull, full.Name);
                state.Notices.Notify(requester.ConnectionId, SystemNoticeKind.FriendListFull, full.Name);
                return;
            }

            FriendRecord a = new(requesterId, requester.Name, requester.Power, requester.ClassId, 0L);
            FriendRecord b = new(targetId, target.Name, target.Power, target.ClassId, 0L);
            requester.Friends[targetId] = b;
            target.Friends[requesterId] = a;
            requesterView = messages.BuildLocked(requester);
            targetView = messages.BuildLocked(target);
            ledger.Add(a, b);
        }

        messages.SendList(requester.ConnectionId, requesterView);
        messages.SendList(target.ConnectionId, targetView);
        state.Achievements?.Reach(requesterId, AchievementCounter.Friends, (uint)requester.Friends.Count);
        state.Achievements?.Reach(targetId, AchievementCounter.Friends, (uint)target.Friends.Count);
        state.Notices.Notify(requester.ConnectionId, SystemNoticeKind.FriendAdded, target.Name);
        state.Notices.Notify(target.ConnectionId, SystemNoticeKind.FriendAdded, requester.Name);
        await state.DrainSavesAsync().ConfigureAwait(false);
    }

    /// <summary>
    /// Raises the offer of a request for the time it has left. It asks no block list: the request was let through when
    /// it was made, and who was blocked then never saw it.
    /// </summary>
    public void Offer(ulong targetConnectionId, FriendInvitation invitation)
    {
        TimeSpan left = invitation.ExpiresAt - time.GetUtcNow();
        if (left > TimeSpan.Zero)
        {
            _ = state.Notices.Offer(
                targetConnectionId,
                SystemNoticeKind.FriendInvite,
                left,
                accept => _ = this.AnswerAsync(invitation, accept),
                invitation.RequesterName);
        }
    }
}
