// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using Carbon.Abstractions.Chat;
using Carbon.Contracts.Social.Notices;
using Carbon.Contracts.Social.Parties;

namespace Carbon.Application.Parties;

/// <summary>Invites a player by name and acts on the answer (ADR-101 D1).</summary>
internal sealed class PartyInviter
{
    private readonly System.Threading.Lock _gate;
    private readonly PartyOnline _online;
    private readonly PartyBook _book;
    private readonly PartyInvitations _invitations;
    private readonly PartyMessages _messages;
    private readonly ISystemNoticeService _notices;
    private readonly IChatBlockList? _blocks;
    private readonly TimeProvider _time;

    public PartyInviter(
        System.Threading.Lock gate,
        PartyOnline online,
        PartyBook book,
        PartyInvitations invitations,
        PartyMessages messages,
        ISystemNoticeService notices,
        IChatBlockList? blocks,
        TimeProvider time)
    {
        _gate = gate;
        _online = online;
        _book = book;
        _invitations = invitations;
        _messages = messages;
        _notices = notices;
        _blocks = blocks;
        _time = time;
    }

    /// <summary>Call under the party gate.</summary>
    public void InviteLocked(ulong connectionId, Guid inviterId, string inviterName, string targetName)
    {
        if (!_online.TryFind(targetName, out ulong targetConnection, out (Guid Id, string Name) target))
        {
            _notices.Notify(connectionId, SystemNoticeKind.PlayerNotFound, targetName);
            return;
        }

        // What is wrong on the inviter's side comes first, so the answer about the other player never depends on a block.
        string? refusal = target.Id == inviterId ? PartyRefusal.Self
            : _book.SeatRefusal(inviterId) ??
              (_book.IsSeated(target.Id) || this.BlockedEitherWay(connectionId, inviterName, targetConnection, target.Name) ? PartyRefusal.Unavailable : null);
        if (refusal is not null)
        {
            _messages.Refuse(connectionId, target.Name, refusal);
            return;
        }

        Guid inviteeId = target.Id;
        if (!_invitations.TryOpen(inviterId, inviteeId, _time.GetUtcNow()))
        {
            return;
        }

        _ = _notices.Offer(
            targetConnection,
            SystemNoticeKind.PartyInvite,
            _invitations.Lifetime,
            accept => this.Answer(inviterId, inviteeId, accept),
            inviterName);
    }

    private void Answer(Guid inviterId, Guid inviteeId, bool accept)
    {
        lock (_gate)
        {
            if (!_invitations.TryTake(inviterId, inviteeId, _time.GetUtcNow()) ||
                !_online.TryFind(inviterId, out ulong inviter, out string inviterName) ||
                !_online.TryFind(inviteeId, out ulong invitee, out string inviteeName))
            {
                return;
            }

            if (!accept)
            {
                _notices.Notify(inviter, SystemNoticeKind.PartyDeclined, inviteeName);
                return;
            }

            string? refusal = _book.SeatRefusal(inviterId) == PartyRefusal.Full ? PartyRefusal.Full
                : this.BlockedEitherWay(inviter, inviterName, invitee, inviteeName) || !_book.CanJoin(inviterId, inviteeId) ? PartyRefusal.Unavailable
                : null;
            if (refusal is not null)
            {
                _messages.Refuse(invitee, inviterName, refusal);
                return;
            }

            PartySeat first = new() { CharacterId = inviterId };
            first.Claim(inviter, inviterName);
            PartySeat second = new() { CharacterId = inviteeId };
            second.Claim(invitee, inviteeName);
            Party party = _book.Join(first, second);
            _messages.Notify(party, SystemNoticeKind.PartyJoined, inviteeName);
            _messages.Publish(party);
        }
    }

    private bool BlockedEitherWay(ulong first, string firstName, ulong second, string secondName) =>
        _blocks is not null && (_blocks.IsBlocking(first, secondName) || _blocks.IsBlocking(second, firstName));
}
