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

            FriendRecord a = new(requesterId, requester.Name, requester.Level, requester.ClassId, 0L);
            FriendRecord b = new(targetId, target.Name, target.Level, target.ClassId, 0L);
            requester.Friends[targetId] = b;
            target.Friends[requesterId] = a;
            requesterView = this.BuildFriendListLocked(requester);
            targetView = this.BuildFriendListLocked(target);
            _state.Saves.Enqueue(store => store.AddFriendshipAsync(a, b));
        }

        _sink.SendFriendList(requester.ConnectionId, requesterView);
        _sink.SendFriendList(target.ConnectionId, targetView);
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
            myView = this.BuildFriendListLocked(me);
            if (_state.ById.TryGetValue(friendId, out other) && other.Friends.Remove(me.CharacterId))
            {
                otherView = this.BuildFriendListLocked(other);
            }

            Guid myId = me.CharacterId;
            _state.Saves.Enqueue(store => store.RemoveFriendshipAsync(myId, friendId));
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

    internal FriendListView BuildFriendListLocked(SocialMember member)
    {
        int count = member.Friends.Count;
        string[] names = new string[count];
        byte[] online = new byte[count];
        ushort[] levels = new ushort[count];
        byte[] classIds = new byte[count];
        long[] lastOnline = new long[count];
        int i = 0;
        foreach (KeyValuePair<Guid, FriendRecord> kvp in member.Friends)
        {
            FriendRecord stored = kvp.Value;
            names[i] = stored.FriendName;
            if (_state.ById.TryGetValue(kvp.Key, out SocialMember? live))
            {
                online[i] = 1;
                levels[i] = live.Level;
                classIds[i] = live.ClassId;
                lastOnline[i] = 0L;
            }
            else
            {
                online[i] = 0;
                levels[i] = stored.Level;
                classIds[i] = stored.ClassId;
                lastOnline[i] = stored.LastOnlineUnixSeconds;
            }

            i++;
        }

        return new FriendListView(names, online, levels, classIds, lastOnline);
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
