// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using Carbon.Abstractions.Chat;
using Carbon.Application.Parties.State;
using Carbon.Contracts.Social.Parties;

namespace Carbon.Application.Parties.Membership;

/// <summary>Who may sit with whom (ADR-101 D1): the refusals of an invitation and of its acceptance. Called under the party gate.</summary>
internal sealed class PartyJoinRule(PartyBook book, IChatBlockList? blocks)
{
    /// <summary>Gets why <paramref name="inviter"/> may not invite <paramref name="target"/>, or <see langword="null"/>.</summary>
    public string? OfInvite((ulong Connection, Guid Id, string Name) inviter, (ulong Connection, Guid Id, string Name) target) =>
        // What is wrong on the inviter's side comes first, so the answer about the other player never depends on a block.
        target.Id == inviter.Id ? PartyRefusal.Self
        : book.SeatRefusal(inviter.Id) ??
          (book.IsSeated(target.Id) || this.BlockedEitherWay(inviter.Connection, inviter.Name, target.Connection, target.Name) ? PartyRefusal.Unavailable : null);

    /// <summary>Gets why the invited player may no longer join the inviter, or <see langword="null"/>.</summary>
    public string? OfAcceptance((ulong Connection, Guid Id, string Name) inviter, (ulong Connection, Guid Id, string Name) invitee) =>
        book.SeatRefusal(inviter.Id) == PartyRefusal.Full ? PartyRefusal.Full
        : this.BlockedEitherWay(inviter.Connection, inviter.Name, invitee.Connection, invitee.Name) || !book.CanJoin(inviter.Id, invitee.Id)
            ? PartyRefusal.Unavailable
            : null;

    private bool BlockedEitherWay(ulong first, string firstName, ulong second, string secondName) =>
        blocks is not null && (blocks.IsBlocking(first, secondName) || blocks.IsBlocking(second, firstName));
}
