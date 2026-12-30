// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Collections.Generic;
using System.Diagnostics.CodeAnalysis;
using Carbon.Contracts.Social.Parties;

namespace Carbon.Application.Parties.State;

/// <summary>
/// The book of seats: every party, who sits in which, and the parties that lapsed. A character sits in at most one. It
/// has no gate, clock or sink; its caller guards it.
/// </summary>
internal sealed class PartyBook
{
    private readonly Dictionary<Guid, Party> _partyOf = [];
    private readonly List<Party> _parties = [];
    private readonly Dictionary<long, Guid> _lapses = []; // Parties that ended because a held seat ran out, and whose.
    private long _lastPartyId;

    public int Count => _parties.Count;

    public Party this[int index] => _parties[index];

    public bool TryGet(Guid characterId, [NotNullWhen(true)] out Party? party) => _partyOf.TryGetValue(characterId, out party);

    public bool IsSeated(Guid characterId) => _partyOf.ContainsKey(characterId);

    public bool Exists(long partyId)
    {
        for (int i = 0; i < _parties.Count; i++)
        {
            if (_parties[i].Id == partyId)
            {
                return true;
            }
        }

        return false;
    }

    public bool TryGetLapse(long partyId, out Guid characterId) => _lapses.TryGetValue(partyId, out characterId);

    public void RecordLapse(long partyId, Guid characterId) => _lapses[partyId] = characterId;

    /// <summary>Why the inviter cannot seat anybody, or <see langword="null"/> when they can.</summary>
    public string? SeatRefusal(Guid inviterId) =>
        !_partyOf.TryGetValue(inviterId, out Party? party) ? null
        : party.LeaderId != inviterId ? PartyRefusal.NotLeader
        : party.IsFull ? PartyRefusal.Full
        : null;

    /// <summary>The invitee is in no party, and the inviter is in none or leads one with a free seat.</summary>
    public bool CanJoin(Guid inviterId, Guid inviteeId) => !_partyOf.ContainsKey(inviteeId) && this.SeatRefusal(inviterId) is null;

    /// <summary>
    /// Seats the invitee in the inviter's party, which is founded with the inviter leading when there is none.
    /// </summary>
    public Party Join(PartySeat inviter, PartySeat invitee)
    {
        if (!_partyOf.TryGetValue(inviter.CharacterId, out Party? party))
        {
            party = new Party(++_lastPartyId, inviter.CharacterId);
            this.Seat(party, inviter);
            _parties.Add(party);
        }

        this.Seat(party, invitee);
        return party;
    }

    /// <summary>Takes the seat at <paramref name="index"/> away.</summary>
    public void Unseat(Party party, int index)
    {
        _ = _partyOf.Remove(party.Seats[index].CharacterId);
        party.RemoveAt(index);
    }

    /// <summary>Ends the party and frees every seat.</summary>
    public void Dissolve(Party party)
    {
        foreach (PartySeat seat in party.Seats)
        {
            _ = _partyOf.Remove(seat.CharacterId);
        }

        party.Clear();
        _ = _parties.Remove(party);
    }

    private void Seat(Party party, PartySeat seat)
    {
        party.Add(seat);
        _partyOf[seat.CharacterId] = party;
    }
}
