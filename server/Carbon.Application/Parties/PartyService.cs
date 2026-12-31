// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Diagnostics.CodeAnalysis;
using Carbon.Abstractions.Social.Parties;
using Carbon.Application.Parties.Invitations;
using Carbon.Application.Parties.Membership;
using Carbon.Application.Parties.State;
using Carbon.Contracts.Social.Notices;
using Carbon.Contracts.Social.Parties;

namespace Carbon.Application.Parties;

/// <summary>
/// A player's party requests (ADR-101): invites, leaving and the leader's commands. One gate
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

    internal PartyService(
        System.Threading.Lock gate,
        PartyOnline online,
        PartyBook book,
        PartyInviter inviter,
        PartyMembership membership,
        PartyMessages messages)
    {
        _gate = gate;
        _online = online;
        _book = book;
        _inviter = inviter;
        _membership = membership;
        _messages = messages;
    }

    /// <inheritdoc/>
    public void Invite(ulong connectionId, string targetName)
    {
        ArgumentNullException.ThrowIfNull(targetName);
        lock (_gate)
        {
            if (_online.TryGet(connectionId, out (Guid Id, string Name) me))
            {
                _inviter.InviteLocked(connectionId, me.Id, me.Name, targetName.Trim());
            }
        }
    }

    /// <inheritdoc/>
    public void Leave(ulong connectionId)
    {
        lock (_gate)
        {
            if (this.TryFindPartyLocked(connectionId, out Guid me, out Party? party))
            {
                _membership.Remove(party, party.IndexOf(me), SystemNoticeKind.PartyLeft);
            }
        }
    }

    /// <inheritdoc/>
    public void Kick(ulong connectionId, string targetName)
    {
        ArgumentNullException.ThrowIfNull(targetName);
        lock (_gate)
        {
            if (this.TryFindMemberLocked(connectionId, targetName.Trim(), out Party? party, out int index))
            {
                _membership.Remove(party, index, SystemNoticeKind.PartyKicked);
            }
        }
    }

    /// <inheritdoc/>
    public void Promote(ulong connectionId, string targetName)
    {
        ArgumentNullException.ThrowIfNull(targetName);
        lock (_gate)
        {
            if (this.TryFindMemberLocked(connectionId, targetName.Trim(), out Party? party, out int index))
            {
                party.Promote(party.Seats[index].CharacterId);
                _messages.Notify(party, SystemNoticeKind.PartyLeaderChanged, party.Seats[index].Name);
                _messages.Publish(party);
            }
        }
    }

    /// <inheritdoc/>
    public void Disband(ulong connectionId)
    {
        lock (_gate)
        {
            if (this.TryFindLedPartyLocked(connectionId, out _, out Party? party))
            {
                _membership.Disband(party);
            }
        }
    }

    /// <summary>The sender's party; one who has none is told so.</summary>
    private bool TryFindPartyLocked(ulong connectionId, out Guid me, [NotNullWhen(true)] out Party? party)
    {
        party = null;
        me = default;
        if (!_online.TryGet(connectionId, out (Guid Id, string Name) sender))
        {
            return false;
        }

        me = sender.Id;
        if (!_book.TryGet(me, out party))
        {
            _messages.Refuse(connectionId, string.Empty, PartyRefusal.NoParty);
            return false;
        }

        return true;
    }

    /// <summary>The party the sender leads; one who does not lead is told so.</summary>
    private bool TryFindLedPartyLocked(ulong connectionId, out Guid me, [NotNullWhen(true)] out Party? party)
    {
        if (!this.TryFindPartyLocked(connectionId, out me, out party))
        {
            return false;
        }

        if (party.LeaderId != me)
        {
            _messages.Refuse(connectionId, string.Empty, PartyRefusal.NotLeader);
            return false;
        }

        return true;
    }

    /// <summary>The seat of another member the leader names.</summary>
    private bool TryFindMemberLocked(ulong connectionId, string target, [NotNullWhen(true)] out Party? party, out int index)
    {
        index = -1;
        if (!this.TryFindLedPartyLocked(connectionId, out Guid leaderId, out party))
        {
            return false;
        }

        index = party.IndexOfName(target);
        if (index < 0 || party.Seats[index].CharacterId == leaderId)
        {
            _messages.Refuse(connectionId, target, index < 0 ? PartyRefusal.NotMember : PartyRefusal.Self);
            return false;
        }

        return true;
    }
}
