// Copyright (c) 2026 PPN Systems. All rights reserved.

using Carbon.Application.Parties.State;
using Carbon.Contracts.Social.Notices;

namespace Carbon.Application.Parties.Membership;

/// <summary>Ends seats and parties: the book changes and the members are told, in one order. Called under the party gate.</summary>
internal sealed class PartyMembership(PartyBook book, PartyMessages messages)
{
    /// <summary>Removes the member at <paramref name="index"/>; a party of one ends.</summary>
    public void Remove(Party party, int index, SystemNoticeKind kind)
    {
        PartySeat gone = party.Seats[index];
        messages.Notify(party, kind, gone.Name);
        book.Unseat(party, index);
        if (gone.IsOnline)
        {
            messages.ClearStatus(gone.ConnectionId);
        }

        if (party.IsTooSmall)
        {
            this.Disband(party);
            return;
        }

        if (party.TrySucceed(gone.CharacterId))
        {
            messages.Notify(party, SystemNoticeKind.PartyLeaderChanged, party.Seats[0].Name);
        }

        messages.Publish(party);
    }

    public void Disband(Party party)
    {
        messages.Notify(party, SystemNoticeKind.PartyDisbanded, null);
        foreach (PartySeat seat in party.Seats)
        {
            if (seat.IsOnline)
            {
                messages.ClearStatus(seat.ConnectionId);
            }
        }

        book.Dissolve(party);
    }
}
