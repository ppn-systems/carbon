// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using Carbon.Abstractions.Chat;
using Carbon.Abstractions.Social.Parties;
using Carbon.Application.Parties.State;
using Carbon.Contracts.Social.Notices;
using Carbon.Contracts.Social.Parties;

namespace Carbon.Application.Parties.Membership;

/// <summary>What the members of a party are told: its status packets and system notices. Called under the party gate.</summary>
internal sealed class PartyMessages(IPartyOutboundSink sink, ISystemNoticeService notices)
{
    /// <summary>Tells a player they are in no party.</summary>
    public void ClearStatus(ulong connectionId) => sink.SendPartyChangedEvent(connectionId, new PartyStatusView([], 0, 0));

    /// <summary>Sends every online member the roster as they see it.</summary>
    public void Publish(Party party)
    {
        int count = party.Seats.Count;
        PartyMemberWire[] members = new PartyMemberWire[count];
        for (int i = 0; i < count; i++)
        {
            members[i] = new PartyMemberWire { Name = party.Seats[i].Name, IsOnline = party.Seats[i].IsOnline };
            party.Seats[i].LastSent = default; // The client's slots moved: send every member's vitals again.
        }

        byte leader = (byte)Math.Max(0, party.IndexOf(party.LeaderId));
        for (int i = 0; i < count; i++)
        {
            if (party.Seats[i].IsOnline)
            {
                sink.SendPartyChangedEvent(party.Seats[i].ConnectionId, new PartyStatusView(members, leader, (byte)i));
            }
        }
    }

    public void Notify(Party party, SystemNoticeKind kind, string? name)
    {
        foreach (PartySeat seat in party.Seats)
        {
            if (seat.IsOnline)
            {
                notices.Notify(seat.ConnectionId, kind, name is null ? [] : [name]);
            }
        }
    }

    /// <summary>Tells an inviter that the other player said no.</summary>
    public void Declined(ulong connectionId, string name) => notices.Notify(connectionId, SystemNoticeKind.PartyDeclined, name);

    public void Refuse(ulong connectionId, string name, string reason) =>
        notices.Notify(connectionId, SystemNoticeKind.PartyRefused, name, reason);
}
