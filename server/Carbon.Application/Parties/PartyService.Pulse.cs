// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Collections.Generic;
using Carbon.Abstractions.Social;
using Carbon.Progression.Rewards;

namespace Carbon.Application.Parties;

/// <content>The twice-a-second step on the tick thread: held seats run out and changed vitals go out.</content>
public sealed partial class PartyService
{
    private readonly List<(Party Party, ulong ConnectionId)> _pulseScratch = new(256);

    /// <summary>
    /// Call from the tick thread, outside every world lock, at most twice a second. Drops members whose held seat ran
    /// out and sends the vitals that changed to the members of their party. Allocates nothing while the roster is steady.
    /// </summary>
    public void Pulse(PartyVitalsReader vitals)
    {
        ArgumentNullException.ThrowIfNull(vitals);
        _pulseScratch.Clear();
        DateTimeOffset now = _time.GetUtcNow();
        lock (_gate)
        {
            for (int p = _parties.Count - 1; p >= 0; p--)
            {
                Party party = _parties[p];
                for (int i = party.Seats.Count - 1; i >= 0 && party.Seats.Count > 0; i--)
                {
                    if (i < party.Seats.Count && party.Seats[i].ConnectionId == 0UL && now >= party.Seats[i].HeldUntil)
                    {
                        Guid lapsed = party.Seats[i].CharacterId;
                        this.RemoveLocked(party, i, Carbon.Contracts.Social.SystemNoticeKind.PartyLeft);
                        if (party.Seats.Count == 0)
                        {
                            _lapses[party.Id] = lapsed;
                        }
                    }
                }
            }

            foreach (Party party in _parties)
            {
                foreach (PartySeat seat in party.Seats)
                {
                    if (seat.ConnectionId != 0UL)
                    {
                        _pulseScratch.Add((party, seat.ConnectionId));
                    }
                }
            }
        }

        Span<ulong> recipients = stackalloc ulong[PartyRewardSplit.MaxMembers];
        foreach ((Party party, ulong connectionId) in _pulseScratch)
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
                    if (seat.ConnectionId == 0UL)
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
                _sink.SendPartyVitals(recipients[..count], (byte)slot, in snapshot);
            }
        }
    }
}
