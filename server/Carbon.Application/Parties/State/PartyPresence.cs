// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using Carbon.Abstractions.World;
using Carbon.Application.Parties.Membership;
using Carbon.Contracts.Social.Notices;

namespace Carbon.Application.Parties.State;

/// <summary>
/// Keeps a member's seat through a disconnect: a relog returns to it while it is held. Parties live in memory only and
/// span every world.
/// </summary>
public sealed class PartyPresence : IPlayerPresenceObserver
{
    private readonly System.Threading.Lock _gate;
    private readonly PartyOnline _online;
    private readonly PartyBook _book;
    private readonly PartyMembership _membership;
    private readonly PartyMessages _messages;
    private readonly TimeSpan _seatHold;
    private readonly TimeProvider _time;

    internal PartyPresence(
        System.Threading.Lock gate, PartyOnline online, PartyBook book, PartyMembership membership, PartyMessages messages, TimeSpan seatHold, TimeProvider time)
    {
        _gate = gate;
        _online = online;
        _book = book;
        _membership = membership;
        _messages = messages;
        _seatHold = seatHold;
        _time = time;
    }

    /// <inheritdoc/>
    public void OnPlayerEntered(ulong connectionId, Guid characterId, string characterName, ulong networkId, ulong power = 100UL, byte classId = 255)
    {
        lock (_gate)
        {
            if (_online.TryGet(connectionId, out (Guid Id, string Name) known))
            {
                if (known.Id == characterId)
                {
                    return; // A zone change.
                }

                this.LeftLocked(connectionId);
            }

            _online.Add(connectionId, characterId, characterName);
            if (_book.TryGet(characterId, out Party? party))
            {
                PartySeat seat = party.SeatOf(characterId);
                if (seat.HasLapsed(_time.GetUtcNow()))
                {
                    _membership.Remove(party, party.IndexOf(characterId), SystemNoticeKind.PartyLeft);
                }
                else
                {
                    seat.Claim(connectionId, characterName);
                    _messages.Publish(party);
                    return;
                }
            }

            _messages.ClearStatus(connectionId);
        }
    }

    /// <inheritdoc/>
    public void OnPlayerLevelChanged(ulong connectionId, Guid characterId, ulong power)
    {
        // The vitals carry the power.
    }

    /// <inheritdoc/>
    public void OnPlayerLeft(ulong connectionId)
    {
        lock (_gate)
        {
            this.LeftLocked(connectionId);
        }
    }

    private void LeftLocked(ulong connectionId)
    {
        if (!_online.TryRemove(connectionId, out (Guid Id, string Name) me) || !_book.TryGet(me.Id, out Party? party))
        {
            return;
        }

        PartySeat seat = party.SeatOf(me.Id);
        if (seat.ConnectionId != connectionId)
        {
            return; // A newer connection already holds the seat.
        }

        seat.Hold(_time.GetUtcNow() + _seatHold);
        _messages.Publish(party);
    }
}
