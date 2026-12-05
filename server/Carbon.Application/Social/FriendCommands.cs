// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Collections.Generic;
using System.Threading.Tasks;
using Carbon.Abstractions.Chat;
using Carbon.Abstractions.Social;
using Carbon.Application.Chat;
using Carbon.Contracts.Social;

namespace Carbon.Application.Social;

/// <summary>
/// Friend commands (ADR-060): requests as Accept/Decline offers, accepting, removing, and the friend list and presence
/// views the presence path sends. All state lives in <see cref="SocialState"/> under its one gate.
/// </summary>
internal sealed class FriendCommands
{
    private readonly SocialState _state;
    private readonly SocialRules _rules;
    private readonly ISocialOutboundSink _sink;
    private readonly IChatBlockList? _blocks;
    private readonly TimeProvider _time;

    public FriendCommands(SocialState state, SocialRules rules, ISocialOutboundSink sink, IChatBlockList? blocks, TimeProvider time)
    {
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

    private ValueTask RequestFriendAsync(ulong connectionId, string? targetName)
    {
        if (!ChatTextSanitizer.TryCleanName(targetName, ChatLimits.MaxNameLength, out string name))
        {
            return _state.RefuseAsync(connectionId, SystemNoticeKind.PlayerNotFound, SocialState.ShortName(targetName));
        }

        SocialMember me;
        SocialMember target;
        lock (_state.Gate)
        {
            if (!_state.ByConnection.TryGetValue(connectionId, out SocialMember? sender) || !sender.FriendsLoaded)
            {
                return ValueTask.CompletedTask;
            }

            me = sender;
            if (string.Equals(name, me.Name, StringComparison.OrdinalIgnoreCase))
            {
                return _state.RefuseAsync(connectionId, SystemNoticeKind.MessageRejected);
            }

            if (!_state.ByName.TryGetValue(name, out SocialMember? found) || !found.FriendsLoaded)
            {
                return _state.RefuseAsync(connectionId, SystemNoticeKind.PlayerNotFound, name);
            }

            target = found;
            if (me.Friends.ContainsKey(target.CharacterId))
            {
                return _state.RefuseAsync(connectionId, SystemNoticeKind.AlreadyFriends, target.Name);
            }

            if (me.Friends.Count >= SocialLimits.MaxFriends)
            {
                return _state.RefuseAsync(connectionId, SystemNoticeKind.FriendListFull, me.Name);
            }

            if (target.Friends.Count >= SocialLimits.MaxFriends)
            {
                return _state.RefuseAsync(connectionId, SystemNoticeKind.FriendListFull, target.Name);
            }

            if (!me.Requests.TryTake(_time.GetUtcNow(), _rules))
            {
                return _state.RefuseAsync(connectionId, SystemNoticeKind.TooManyRequests);
            }
        }

        // A player who blocked the sender never sees the request; the sender is not told (ADR-060 D3).
        if (_blocks?.IsBlocking(target.ConnectionId, me.Name) != true)
        {
            Guid requesterId = me.CharacterId;
            Guid targetId = target.CharacterId;
            _ = _state.Notices.Offer(
                target.ConnectionId,
                SystemNoticeKind.FriendInvite,
                TimeSpan.FromSeconds(_rules.OfferLifetimeSeconds),
                accept => _ = this.CompleteFriendRequestAsync(requesterId, targetId, accept),
                me.Name);
        }

        _state.Notices.Notify(connectionId, SystemNoticeKind.FriendRequestSent, target.Name);
        return ValueTask.CompletedTask;
    }

    private async Task CompleteFriendRequestAsync(Guid requesterId, Guid targetId, bool accept)
    {
        SocialMember requester;
        SocialMember target;
        string[] requesterNames;
        byte[] requesterOnline;
        string[] targetNames;
        byte[] targetOnline;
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

            if (requester.Friends.ContainsKey(targetId))
            {
                _state.Notices.Notify(target.ConnectionId, SystemNoticeKind.AlreadyFriends, requester.Name);
                return;
            }

            SocialMember? full = requester.Friends.Count >= SocialLimits.MaxFriends ? requester
                : target.Friends.Count >= SocialLimits.MaxFriends ? target
                : null;
            if (full is not null)
            {
                _state.Notices.Notify(target.ConnectionId, SystemNoticeKind.FriendListFull, full.Name);
                _state.Notices.Notify(requester.ConnectionId, SystemNoticeKind.FriendListFull, full.Name);
                return;
            }

            requester.Friends[targetId] = target.Name;
            target.Friends[requesterId] = requester.Name;
            (requesterNames, requesterOnline) = this.BuildFriendListLocked(requester);
            (targetNames, targetOnline) = this.BuildFriendListLocked(target);
            FriendRecord a = new(requesterId, requester.Name);
            FriendRecord b = new(targetId, target.Name);
            _state.Saves.Enqueue(store => store.AddFriendshipAsync(a, b));
        }

        _sink.SendFriendList(requester.ConnectionId, requesterNames, requesterOnline);
        _sink.SendFriendList(target.ConnectionId, targetNames, targetOnline);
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

        string friendName;
        string[] myNames;
        byte[] myOnline;
        SocialMember? other;
        string[]? otherNames = null;
        byte[]? otherOnline = null;
        string myName;
        lock (_state.Gate)
        {
            if (!_state.ByConnection.TryGetValue(connectionId, out SocialMember? me))
            {
                return;
            }

            Guid friendId = Guid.Empty;
            friendName = string.Empty;
            foreach (KeyValuePair<Guid, string> kvp in me.Friends)
            {
                if (string.Equals(kvp.Value, name, StringComparison.OrdinalIgnoreCase))
                {
                    friendId = kvp.Key;
                    friendName = kvp.Value;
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
            (myNames, myOnline) = this.BuildFriendListLocked(me);
            if (_state.ById.TryGetValue(friendId, out other) && other.Friends.Remove(me.CharacterId))
            {
                (otherNames, otherOnline) = this.BuildFriendListLocked(other);
            }

            Guid myId = me.CharacterId;
            _state.Saves.Enqueue(store => store.RemoveFriendshipAsync(myId, friendId));
        }

        _sink.SendFriendList(connectionId, myNames, myOnline);
        _state.Notices.Notify(connectionId, SystemNoticeKind.FriendRemoved, friendName);
        if (other is not null && otherNames is not null)
        {
            _sink.SendFriendList(other.ConnectionId, otherNames, otherOnline!);
            _state.Notices.Notify(other.ConnectionId, SystemNoticeKind.FriendRemoved, myName);
        }

        await _state.DrainSavesAsync().ConfigureAwait(false);
    }

    internal (string[] Names, byte[] Online) BuildFriendListLocked(SocialMember member)
    {
        string[] names = new string[member.Friends.Count];
        byte[] online = new byte[names.Length];
        int i = 0;
        foreach (KeyValuePair<Guid, string> kvp in member.Friends)
        {
            names[i] = kvp.Value;
            online[i] = _state.ById.ContainsKey(kvp.Key) ? (byte)1 : (byte)0;
            i++;
        }

        return (names, online);
    }

    internal void CollectOnlineFriendsLocked(SocialMember member, List<ulong> output)
    {
        foreach (Guid friendId in member.Friends.Keys)
        {
            if (_state.ById.TryGetValue(friendId, out SocialMember? friend) && friend.Friends.ContainsKey(member.CharacterId))
            {
                output.Add(friend.ConnectionId);
            }
        }
    }
}
