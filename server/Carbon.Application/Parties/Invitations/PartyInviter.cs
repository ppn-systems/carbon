// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using Carbon.Abstractions.Chat;
using Carbon.Application.Parties.Membership;
using Carbon.Application.Parties.State;
using Carbon.Contracts.Social.Notices;

namespace Carbon.Application.Parties.Invitations;

/// <summary>Invites a player by name (ADR-101 D1).</summary>
internal sealed class PartyInviter(
    PartyOnline online,
    PartyJoinRule rule,
    PartyInvitations invitations,
    PartyInviteAnswering answering,
    PartyMessages messages,
    ISystemNoticeService notices,
    TimeProvider time)
{
    /// <summary>Call under the party gate.</summary>
    public void InviteLocked(ulong connectionId, Guid inviterId, string inviterName, string targetName)
    {
        if (!online.TryFind(targetName, out ulong targetConnection, out (Guid Id, string Name) target))
        {
            notices.Notify(connectionId, SystemNoticeKind.PlayerNotFound, targetName);
            return;
        }

        string? refusal = rule.OfInvite((connectionId, inviterId, inviterName), (targetConnection, target.Id, target.Name));
        if (refusal is not null)
        {
            messages.Refuse(connectionId, target.Name, refusal);
            return;
        }

        Guid inviteeId = target.Id;
        if (!invitations.TryOpen(inviterId, inviteeId, time.GetUtcNow()))
        {
            return;
        }

        _ = notices.Offer(
            targetConnection,
            SystemNoticeKind.PartyInvite,
            invitations.Lifetime,
            accept => answering.Answer(inviterId, inviteeId, accept),
            inviterName);
    }
}
