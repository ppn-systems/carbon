// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using Carbon.Abstractions.Chat;
using Carbon.Abstractions.Social;
using Carbon.Contracts.Social;
using Carbon.Contracts.Social.Notices;
using Carbon.Contracts.Social.Parties;
using Carbon.Progression.Rewards;

namespace Carbon.Application.Parties;

/// <summary>
/// A player's party requests (ADR-101): invites, leaving and the leader's commands, and pings (ADR-122 D4). One gate
/// guards the parties; it is never held while a world lock is taken.
/// </summary>
public sealed class PartyService : IPartyService
{
    private readonly System.Threading.Lock _gate;
    private readonly PartyOnline _online;
    private readonly PartyBook _book;
    private readonly PartyInviter _inviter;
    private readonly PartyMembership _membership;
    private readonly PartyMessages _messages;
    private readonly IPartyOutboundSink _sink;
    private readonly IChatBlockList? _blocks;
    private readonly Func<ulong, string> _worldOf;
    private readonly TimeProvider _time;

    internal PartyService(
        System.Threading.Lock gate,
        PartyOnline online,
        PartyBook book,
        PartyInviter inviter,
        PartyMembership membership,
        PartyMessages messages,
        IPartyOutboundSink sink,
        IChatBlockList? blocks,
        Func<ulong, string> worldOf,
        TimeProvider time)
    {
        _gate = gate;
        _online = online;
        _book = book;
        _inviter = inviter;
        _membership = membership;
        _messages = messages;
        _sink = sink;
        _blocks = blocks;
        _worldOf = worldOf;
        _time = time;
    }

    /// <inheritdoc/>
    public void Command(ulong connectionId, PartyAction action, string? targetName)
    {
        string target = (targetName ?? string.Empty).Trim();
        if (target.Length > SocialLimits.MaxPartyTargetLength)
        {
            return;
        }

        lock (_gate)
        {
            if (!_online.TryGet(connectionId, out (Guid Id, string Name) me))
            {
                return;
            }

            if (action == PartyAction.Invite)
            {
                _inviter.InviteLocked(connectionId, me.Id, me.Name, target);
                return;
            }

            if (!_book.TryGet(me.Id, out Party? party))
            {
                _messages.Refuse(connectionId, string.Empty, PartyRefusal.NoParty);
                return;
            }

            if (action == PartyAction.Leave)
            {
                _membership.Remove(party, party.IndexOf(me.Id), SystemNoticeKind.PartyLeft);
                return;
            }

            if (party.LeaderId != me.Id)
            {
                _messages.Refuse(connectionId, string.Empty, PartyRefusal.NotLeader);
                return;
            }

            if (action == PartyAction.Disband)
            {
                _membership.Disband(party);
                return;
            }

            this.CommandMemberLocked(connectionId, me.Id, party, action, target);
        }
    }

    /// <inheritdoc/>
    public void Ping(ulong connectionId, int tileX, int tileY, PartyPingKind kind)
    {
        if (kind is < PartyPingKind.Go or > PartyPingKind.Loot ||
            tileX is < -SocialLimits.MaxPartyPingTile or > SocialLimits.MaxPartyPingTile ||
            tileY is < -SocialLimits.MaxPartyPingTile or > SocialLimits.MaxPartyPingTile)
        {
            return;
        }

        Span<ulong> members = stackalloc ulong[PartyRewardSplit.MaxMembers];
        int count = 0;
        string name;
        lock (_gate)
        {
            if (!_online.TryGet(connectionId, out (Guid Id, string Name) me) || !_book.TryGet(me.Id, out Party? party) ||
                !party.SeatOf(me.Id).TryTakePing(_time.GetUtcNow()))
            {
                return;
            }

            name = me.Name;
            // By index: enumerating the list through its interface would box on every call.
            for (int i = 0; i < party.Seats.Count; i++)
            {
                PartySeat seat = party.Seats[i];
                if (seat.IsOnline)
                {
                    members[count++] = seat.ConnectionId;
                }
            }
        }

        // Outside the gate: the world lookup and the block list are the world's and the chat's.
        string world = _worldOf(connectionId);
        int kept = 0;
        for (int i = 0; i < count; i++)
        {
            ulong member = members[i];
            if (string.Equals(_worldOf(member), world, StringComparison.Ordinal) &&
                (member == connectionId || _blocks?.IsBlocking(member, name) != true))
            {
                members[kept++] = member;
            }
        }

        _sink.SendPartyPingedEvent(members[..kept], name, tileX, tileY, kind);
    }

    /// <summary>The leader's commands that name a member: kick and promote.</summary>
    private void CommandMemberLocked(ulong connectionId, Guid leaderId, Party party, PartyAction action, string target)
    {
        int index = party.IndexOfName(target);
        if (index < 0 || party.Seats[index].CharacterId == leaderId)
        {
            _messages.Refuse(connectionId, target, index < 0 ? PartyRefusal.NotMember : PartyRefusal.Self);
        }
        else if (action == PartyAction.Kick)
        {
            _membership.Remove(party, index, SystemNoticeKind.PartyKicked);
        }
        else if (action == PartyAction.Promote)
        {
            party.Promote(party.Seats[index].CharacterId);
            _messages.Notify(party, SystemNoticeKind.PartyLeaderChanged, party.Seats[index].Name);
            _messages.Publish(party);
        }
    }
}
