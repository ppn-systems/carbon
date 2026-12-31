// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Collections.Generic;
using Carbon.Abstractions.Social.Parties;

namespace Carbon.Application.Parties.State;

/// <summary>
/// Reads who is in whose party (ADR-101), across every world. It takes the party gate only, so the world tick may call it
/// under its own lock.
/// </summary>
public sealed class PartyRoster : IPartyRoster, IPartyChannel
{
    private readonly System.Threading.Lock _gate;
    private readonly PartyOnline _online;
    private readonly PartyBook _book;

    internal PartyRoster(System.Threading.Lock gate, PartyOnline online, PartyBook book)
    {
        _gate = gate;
        _online = online;
        _book = book;
    }

    /// <summary>Gets the number of parties.</summary>
    internal int Count
    {
        get
        {
            lock (_gate)
            {
                return _book.Count;
            }
        }
    }

    /// <inheritdoc/>
    public bool TryCollectPartyRecipients(ulong connectionId, List<ulong> output)
    {
        ArgumentNullException.ThrowIfNull(output);
        lock (_gate)
        {
            if (!_online.TryGet(connectionId, out (Guid Id, string Name) me) || !_book.TryGet(me.Id, out Party? party))
            {
                return false;
            }

            // By index: enumerating the list through its interface would box on every call.
            for (int i = 0; i < party.Seats.Count; i++)
            {
                PartySeat seat = party.Seats[i];
                if (seat.IsOnline)
                {
                    output.Add(seat.ConnectionId);
                }
            }

            return true;
        }
    }

    /// <inheritdoc/>
    public int CopyMembers(Guid characterId, Span<PartyMemberRef> members)
    {
        lock (_gate)
        {
            if (!_book.TryGet(characterId, out Party? party))
            {
                return 0;
            }

            for (int i = 0; i < party.Seats.Count; i++)
            {
                members[i] = new PartyMemberRef(party.Seats[i].CharacterId, party.Seats[i].ConnectionId);
            }

            return party.Seats.Count;
        }
    }

    /// <summary>Gets the leader of the party a character is in.</summary>
    public bool TryGetLeader(Guid characterId, out Guid leaderId)
    {
        lock (_gate)
        {
            bool found = _book.TryGet(characterId, out Party? party);
            leaderId = found ? party!.LeaderId : Guid.Empty;
            return found;
        }
    }

    /// <summary>Gets the id of the party a character is in.</summary>
    public bool TryGetPartyId(Guid characterId, out long partyId)
    {
        lock (_gate)
        {
            bool found = _book.TryGet(characterId, out Party? party);
            partyId = found ? party!.Id : 0L;
            return found;
        }
    }

    /// <inheritdoc/>
    public bool TryGetLapse(long partyId, out Guid characterId)
    {
        lock (_gate)
        {
            return _book.TryGetLapse(partyId, out characterId);
        }
    }

    /// <inheritdoc/>
    public bool Exists(long partyId)
    {
        lock (_gate)
        {
            return _book.Exists(partyId);
        }
    }

    /// <inheritdoc/>
    public int TakeLootTurn(Guid characterId)
    {
        lock (_gate)
        {
            return _book.TryGet(characterId, out Party? party) ? party.TakeLootTurn() : 0;
        }
    }
}
