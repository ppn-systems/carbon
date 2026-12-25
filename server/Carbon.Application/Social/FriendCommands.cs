// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Collections.Generic;
using System.Threading.Tasks;
using Carbon.Abstractions.Chat;
using Carbon.Abstractions.Social;
using Carbon.Application.Chat;
using Carbon.Contracts.Social;
using Carbon.Progression.Achievements;
using Carbon.Social.Friends;

namespace Carbon.Application.Social;

/// <summary>
/// Friend commands (ADR-060): requests as Accept/Decline offers, accepting and removing. All state lives in
/// <see cref="SocialState"/> under its one gate.
/// </summary>
internal sealed class FriendCommands
{
    private readonly SocialState _state;
    private readonly SocialRules _rules;
    private readonly ISocialOutboundSink _sink;
    private readonly IChatBlockList? _blocks;
    private readonly TimeProvider _time;
    private readonly FriendLists _lists;
    private readonly FriendshipLedger _ledger;

    public FriendCommands(
        SocialState state,
        SocialRules rules,
        ISocialOutboundSink sink,
        IChatBlockList? blocks,
        TimeProvider time,
        FriendLists lists,
        FriendshipLedger ledger)
    {
        _lists = lists;
        _ledger = ledger;
        _state = state;
        _rules = rules;
        _sink = sink;
        _blocks = blocks;
        _time = time;
    }

    public ValueTask HandleAsync(ulong connectionId, FriendAction action, string? targetName) => action switch
    {
        FriendAction.Request => this.RequestFriendAsync(connectionId, targetName),
        FriendAction.Remove => this.RemoveFriendAsync(connectionId, targetName),
        FriendAction.None => _state.RefuseAsync(connectionId, SystemNoticeKind.MessageRejected),
        _ => _state.RefuseAsync(connectionId, SystemNoticeKind.MessageRejected),
    };

    private async ValueTask RequestFriendAsync(ulong connectionId, string? targetName)
    {
        if (!ChatTextSanitizer.TryCleanName(targetName, ChatLimits.MaxNameLength, out string name))
        {
            await _state.RefuseAsync(connectionId, SystemNoticeKind.PlayerNotFound, SocialState.ShortName(targetName)).ConfigureAwait(false);
        }
        else if (await this.HasListAsync(connectionId).ConfigureAwait(false))
        {
            await this.OfferFriendshipAsync(connectionId, name).ConfigureAwait(false);
        }
    }

    // A request reads a list that could not be read before; while it cannot, nothing is judged by it.
    private ValueTask<bool> HasListAsync(ulong connectionId)
    {
        SocialMember? member;
        lock (_state.Gate)
        {
            _ = _state.ByConnection.TryGetValue(connectionId, out member);
        }

        return member is null ? ValueTask.FromResult(false) : this.ReadyOrSaySoAsync(member);
    }

    private async ValueTask<bool> ReadyOrSaySoAsync(SocialMember member)
    {
        if (await _lists.IsReadyAsync(member).ConfigureAwait(false))
        {
            return true;
        }

        _state.Notices.Notify(member.ConnectionId, SystemNoticeKind.FriendsUnavailable);
        return false;
    }

    private ValueTask OfferFriendshipAsync(ulong connectionId, string name)
    {
        SocialMember me;
        SocialMember target;
        lock (_state.Gate)
        {
            if (!_state.ByConnection.TryGetValue(connectionId, out SocialMember? sender))
            {
                return ValueTask.CompletedTask;
            }

            if (!sender.FriendsLoaded)
            {
                return _state.RefuseAsync(connectionId, SystemNoticeKind.FriendsUnavailable);
            }

            me = sender;
            if (string.Equals(name, me.Name, StringComparison.OrdinalIgnoreCase))
            {
                return _state.RefuseAsync(connectionId, SystemNoticeKind.MessageRejected);
            }

            if (!_state.ByName.TryGetValue(name, out SocialMember? found))
            {
                return _state.RefuseAsync(connectionId, SystemNoticeKind.PlayerNotFound, name);
            }

            if (!found.FriendsLoaded)
            {
                return _state.RefuseAsync(connectionId, SystemNoticeKind.FriendsUnavailable);
            }

            target = found;
            switch (Friendship.Judge(me.Friends.ContainsKey(target.CharacterId), me.Friends.Count, target.Friends.Count))
            {
                case FriendshipRefusal.AlreadyFriends:
                    return _state.RefuseAsync(connectionId, SystemNoticeKind.AlreadyFriends, target.Name);
                case FriendshipRefusal.RequesterListFull:
                    return _state.RefuseAsync(connectionId, SystemNoticeKind.FriendListFull, me.Name);
                case FriendshipRefusal.TargetListFull:
                    return _state.RefuseAsync(connectionId, SystemNoticeKind.FriendListFull, target.Name);
                case FriendshipRefusal.None:
                default:
                    break;
            }

            if (!me.Requests.TryTake(_time.GetUtcNow(), _rules.MaxRequests, _rules.RequestWindowSeconds))
            {
                return _state.RefuseAsync(connectionId, SystemNoticeKind.TooManyRequests);
            }
        }

        // A player who blocked the sender never sees the request; the sender is not told (ADR-060 D3).
        if (_blocks?.IsBlocking(target.ConnectionId, me.Name) != true)
        {
            this.Invite(
                target.ConnectionId,
                new Invitation(me.CharacterId, me.Name, target.CharacterId, _time.GetUtcNow() + TimeSpan.FromSeconds(_rules.OfferLifetimeSeconds)));
        }

        _state.Notices.Notify(connectionId, SystemNoticeKind.FriendRequestSent, target.Name);
        return ValueTask.CompletedTask;
    }

    private void Invite(ulong targetConnectionId, Invitation invitation)
    {
        TimeSpan left = invitation.ExpiresAt - _time.GetUtcNow();
        if (left > TimeSpan.Zero)
        {
            _ = _state.Notices.Offer(
                targetConnectionId,
                SystemNoticeKind.FriendInvite,
                left,
                accept => _ = this.CompleteFriendRequestAsync(invitation, accept),
                invitation.RequesterName);
        }
    }

    private async Task CompleteFriendRequestAsync(Invitation invitation, bool accept)
    {
        (Guid requesterId, _, Guid targetId, _) = invitation;
        SocialMember requester;
        SocialMember target;
        FriendListView requesterView;
        FriendListView targetView;
        lock (_state.Gate)
        {
            if (!_state.ById.TryGetValue(targetId, out SocialMember? t))
            {
                return;
            }

            target = t;
            if (!_state.ById.TryGetValue(requesterId, out SocialMember? r))
            {
                if (accept)
                {
                    _state.Notices.Notify(target.ConnectionId, SystemNoticeKind.OfferExpired);
                }

                return;
            }

            requester = r;
            if (!accept)
            {
                _state.Notices.Notify(requester.ConnectionId, SystemNoticeKind.RequestDeclined, target.Name);
                return;
            }

            // Neither an unread list nor its limit can be judged. The client took the buttons away with the answer, so
            // the offer is raised again for the time it has left.
            if (!requester.FriendsLoaded || !target.FriendsLoaded)
            {
                _state.Notices.Notify(target.ConnectionId, SystemNoticeKind.FriendsUnavailable);
                this.Invite(target.ConnectionId, invitation);
                return;
            }

            FriendshipRefusal refusal = Friendship.Judge(requester.Friends.ContainsKey(targetId), requester.Friends.Count, target.Friends.Count);
            if (refusal == FriendshipRefusal.AlreadyFriends)
            {
                _state.Notices.Notify(target.ConnectionId, SystemNoticeKind.AlreadyFriends, requester.Name);
                return;
            }

            if (refusal != FriendshipRefusal.None)
            {
                SocialMember full = refusal == FriendshipRefusal.RequesterListFull ? requester : target;
                _state.Notices.Notify(target.ConnectionId, SystemNoticeKind.FriendListFull, full.Name);
                _state.Notices.Notify(requester.ConnectionId, SystemNoticeKind.FriendListFull, full.Name);
                return;
            }

            FriendRecord a = new(requesterId, requester.Name, requester.Power, requester.ClassId, 0L);
            FriendRecord b = new(targetId, target.Name, target.Power, target.ClassId, 0L);
            requester.Friends[targetId] = b;
            target.Friends[requesterId] = a;
            requesterView = _lists.BuildLocked(requester);
            targetView = _lists.BuildLocked(target);
            _ledger.Add(a, b);
        }

        _sink.SendFriendList(requester.ConnectionId, requesterView);
        _sink.SendFriendList(target.ConnectionId, targetView);
        _state.Achievements?.Reach(requesterId, AchievementCounter.Friends, (uint)requester.Friends.Count);
        _state.Achievements?.Reach(targetId, AchievementCounter.Friends, (uint)target.Friends.Count);
        _state.Notices.Notify(requester.ConnectionId, SystemNoticeKind.FriendAdded, target.Name);
        _state.Notices.Notify(target.ConnectionId, SystemNoticeKind.FriendAdded, requester.Name);
        await _state.DrainSavesAsync().ConfigureAwait(false);
    }

    private async ValueTask RemoveFriendAsync(ulong connectionId, string? targetName)
    {
        if (!ChatTextSanitizer.TryCleanName(targetName, ChatLimits.MaxNameLength, out string name))
        {
            await _state.RefuseAsync(connectionId, SystemNoticeKind.PlayerNotFound, SocialState.ShortName(targetName)).ConfigureAwait(false);
            return;
        }

        if (!await this.HasListAsync(connectionId).ConfigureAwait(false))
        {
            return;
        }

        string friendName;
        FriendListView myView;
        SocialMember? other;
        FriendListView? otherView = null;
        string myName;
        lock (_state.Gate)
        {
            if (!_state.ByConnection.TryGetValue(connectionId, out SocialMember? me))
            {
                return;
            }

            if (!me.FriendsLoaded)
            {
                _state.Notices.Notify(connectionId, SystemNoticeKind.FriendsUnavailable);
                return;
            }

            Guid friendId = Guid.Empty;
            friendName = string.Empty;
            foreach (KeyValuePair<Guid, FriendRecord> kvp in me.Friends)
            {
                if (string.Equals(kvp.Value.FriendName, name, StringComparison.OrdinalIgnoreCase))
                {
                    friendId = kvp.Key;
                    friendName = kvp.Value.FriendName;
                    break;
                }
            }

            if (friendId == Guid.Empty)
            {
                _state.Notices.Notify(connectionId, SystemNoticeKind.PlayerNotFound, name);
                return;
            }

            myName = me.Name;
            _ = me.Friends.Remove(friendId);
            myView = _lists.BuildLocked(me);
            if (_state.ById.TryGetValue(friendId, out other) && other.Friends.Remove(me.CharacterId))
            {
                otherView = _lists.BuildLocked(other);
            }

            _ledger.Remove(me.CharacterId, friendId);
        }

        _sink.SendFriendList(connectionId, myView);
        _state.Notices.Notify(connectionId, SystemNoticeKind.FriendRemoved, friendName);
        if (other is not null && otherView is not null)
        {
            _sink.SendFriendList(other.ConnectionId, otherView);
            _state.Notices.Notify(other.ConnectionId, SystemNoticeKind.FriendRemoved, myName);
        }

        await _state.DrainSavesAsync().ConfigureAwait(false);
    }

    /// <summary>A friend request as its offer carries it.</summary>
    private sealed record Invitation(Guid RequesterId, string RequesterName, Guid TargetId, DateTimeOffset ExpiresAt);
}
