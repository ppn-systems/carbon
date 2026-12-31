// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using Carbon.Application.Parties.Membership;
using Carbon.Application.Parties.State;
using Carbon.Contracts.Social.Notices;

namespace Carbon.Application.Parties.Invitations;

/// <summary>Acts on the answer to an invitation (ADR-101 D1). Takes the party gate.</summary>
internal sealed class PartyInviteAnswering(
    System.Threading.Lock gate,
    PartyOnline online,
    PartyBook book,
    PartyInvitations invitations,
    PartyJoinRule rule,
    PartyMessages messages,
    TimeProvider time)
{
    public void Answer(Guid inviterId, Guid inviteeId, bool accept)
    {
        lock (gate)
        {
            if (!invitations.TryTake(inviterId, inviteeId, time.GetUtcNow()) ||
                !online.TryFind(inviterId, out ulong inviter, out string inviterName) ||
                !online.TryFind(inviteeId, out ulong invitee, out string inviteeName))
            {
                return;
            }

            if (!accept)
            {
                messages.Declined(inviter, inviteeName);
                return;
            }

            string? refusal = rule.OfAcceptance((inviter, inviterId, inviterName), (invitee, inviteeId, inviteeName));
            if (refusal is not null)
            {
                messages.Refuse(invitee, inviterName, refusal);
                return;
            }

            PartySeat first = new() { CharacterId = inviterId };
            first.Claim(inviter, inviterName);
            PartySeat second = new() { CharacterId = inviteeId };
            second.Claim(invitee, inviteeName);
            Party party = book.Join(first, second);
            messages.Notify(party, SystemNoticeKind.PartyJoined, inviteeName);
            messages.Publish(party);
        }
    }
}
