// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Collections.Generic;
using Carbon.Abstractions.Social.Parties;
using Carbon.Application.Parties.Membership;
using Carbon.Application.Parties.State;
using Carbon.Contracts.Social.Notices;
using Carbon.Progression.Rewards;

namespace Carbon.Application.Parties;

/// <summary>The twice-a-second step on the tick thread: held seats run out and changed vitals go out.</summary>
public sealed class PartyHeartbeat
{
    private readonly System.Threading.Lock _gate;
    private readonly PartyBook _book;
    private readonly PartyMembership _membership;
    private readonly IPartyOutboundSink _sink;
    private readonly TimeProvider _time;
    private readonly List<(Party Party, ulong ConnectionId)> _scratch = new(256);

    internal PartyHeartbeat(System.Threading.Lock gate, PartyBook book, PartyMembership membership, IPartyOutboundSink sink, TimeProvider time)
    {
        _gate = gate;
        _book = book;
        _membership = membership;
        _sink = sink;
        _time = time;
    }

    /// <summary>
    /// Call from the tick thread, outside every world lock, at most twice a second. Drops members whose held seat ran
    /// out and sends the vitals that changed to the members of their party. Allocates nothing while the roster is steady.
    /// </summary>
    public void Pulse(PartyVitalsReader vitals)
    {
        ArgumentNullException.ThrowIfNull(vitals);
        _scratch.Clear();
        DateTimeOffset now = _time.GetUtcNow();
        lock (_gate)
        {
            this.DropLapsedLocked(now);
            for (int p = 0; p < _book.Count; p++)
            {
                Party party = _book[p];
                for (int i = 0; i < party.Seats.Count; i++)
                {
                    if (party.Seats[i].IsOnline)
                    {
                        _scratch.Add((party, party.Seats[i].ConnectionId));
                    }
                }
            }
        }

        Span<ulong> recipients = stackalloc ulong[PartyRewardSplit.MaxMembers];
        foreach ((Party party, ulong connectionId) in _scratch)
        {
            if (!vitals(connectionId, out PartyVitalsSnapshot snapshot))
            {
                continue;
            }

            int slot = -1;
            int count = 0;
            lock (_gate)
            {
                for (int i = 0; i < party.Seats.Count; i++)
                {
                    PartySeat seat = party.Seats[i];
                    if (!seat.IsOnline)
                    {
                        continue;
                    }

                    recipients[count++] = seat.ConnectionId;
                    if (seat.ConnectionId == connectionId && seat.LastSent != snapshot)
                    {
                        seat.LastSent = snapshot;
                        slot = i;
                    }
                }
            }

            if (slot >= 0)
            {
                _sink.SendPartyVitalsChangedEvent(recipients[..count], (byte)slot, in snapshot);
            }
        }
    }

    private void DropLapsedLocked(DateTimeOffset now)
    {
        for (int p = _book.Count - 1; p >= 0; p--)
        {
            Party party = _book[p];
            for (int i = party.Seats.Count - 1; i >= 0; i--)
            {
                // A removal can end the party and empty the list under the loop.
                if (i < party.Seats.Count && party.Seats[i].HasLapsed(now))
                {
                    Guid lapsed = party.Seats[i].CharacterId;
                    _membership.Remove(party, i, SystemNoticeKind.PartyLeft);
                    if (party.Seats.Count == 0)
                    {
                        _book.RecordLapse(party.Id, lapsed);
                    }
                }
            }
        }
    }
}
