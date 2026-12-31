// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Collections.Generic;
using System.Threading;
using Carbon.Abstractions.Identity;
using Carbon.Contracts.Common.Discovery;

namespace Carbon.Application.Identity.Guests;

/// <summary>
/// Who is in an open local world besides its owner (ADR-203 D2, D7): at most <see cref="MaxPlayers"/> with the owner. It
/// opens and shuts the door under its own lock, so that nobody takes a place while the world is being shut.
/// </summary>
/// <param name="door">The door of this server.</param>
public sealed class GuestSeats(WorldDoor door) : IGuestSeats
{
    /// <summary>How many players an open world holds, the owner among them.</summary>
    public const int MaxPlayers = LanCall.MaxCapacity;

    private readonly Lock _gate = new();
    private readonly Dictionary<ulong, GuestSeat> _seats = [];
    private readonly HashSet<Guid> _sentOut = [];
    private readonly HashSet<Guid> _visitors = [];

    /// <summary>Raised after the guests changed, outside the lock.</summary>
    public event Action? Changed;

    /// <inheritdoc/>
    public SeatOutcome TrySeat(ulong connectionId, Guid accountId, string username, string? address)
    {
        ArgumentNullException.ThrowIfNull(username);
        if (!door.IsLocalWorld || door.IsOwnerName(username))
        {
            return SeatOutcome.Seated;
        }

        lock (_gate)
        {
            if (!door.IsOpen)
            {
                return SeatOutcome.Closed;
            }

            if (_sentOut.Contains(accountId))
            {
                return SeatOutcome.SentOut;
            }

            // The account's newer connection takes over its place.
            this.RemoveAccountLocked(accountId);
            if (_seats.Count >= MaxPlayers - 1)
            {
                return SeatOutcome.Full;
            }

            _seats[connectionId] = new GuestSeat(connectionId, accountId, username, address);
            _ = _visitors.Add(accountId);
        }

        this.Changed?.Invoke();
        return SeatOutcome.Seated;
    }

    /// <inheritdoc/>
    public void Leave(ulong connectionId)
    {
        bool left;
        lock (_gate)
        {
            left = _seats.Remove(connectionId);
        }

        if (left)
        {
            this.Changed?.Invoke();
        }
    }

    /// <summary>Gets how many players are in: the guests, and the owner.</summary>
    public int Players
    {
        get
        {
            lock (_gate)
            {
                return _seats.Count + 1;
            }
        }
    }

    /// <summary>Gets the names of the guests, sorted.</summary>
    public List<string> Names()
    {
        lock (_gate)
        {
            List<string> names = [];
            foreach (GuestSeat seat in _seats.Values)
            {
                names.Add(seat.Username);
            }

            names.Sort(StringComparer.OrdinalIgnoreCase);
            return names;
        }
    }

    /// <summary>Opens the door; whoever was sent out may come again.</summary>
    public void Open()
    {
        lock (_gate)
        {
            if (!door.IsOpen)
            {
                _sentOut.Clear();
                door.Open();
            }
        }

        this.Changed?.Invoke();
    }

    /// <summary>Shuts the door and takes every place away.</summary>
    /// <returns>Whom to let go: the seated connections, and every account that came in while the door was open.</returns>
    public GuestDeparture Shut()
    {
        GuestDeparture gone;
        lock (_gate)
        {
            door.Shut();
            gone = new GuestDeparture([.. _seats.Values], [.. _visitors]);
            _seats.Clear();
            _visitors.Clear();
        }

        this.Changed?.Invoke();
        return gone;
    }

    /// <summary>Sends the guest called <paramref name="username"/> out, to stay out until the door is opened anew.</summary>
    /// <returns>The place it had, or <see langword="null"/> when nobody is called that.</returns>
    public GuestSeat? SendOut(string username)
    {
        GuestSeat? found = null;
        lock (_gate)
        {
            foreach (GuestSeat seat in _seats.Values)
            {
                if (string.Equals(seat.Username, username, StringComparison.OrdinalIgnoreCase))
                {
                    found = seat;
                    break;
                }
            }

            if (found is { } leaving)
            {
                _ = _seats.Remove(leaving.ConnectionId);
                _ = _sentOut.Add(leaving.AccountId);
                door.Bar(leaving.Address);
            }
        }

        if (found is not null)
        {
            this.Changed?.Invoke();
        }

        return found;
    }

    private void RemoveAccountLocked(Guid accountId)
    {
        foreach (GuestSeat seat in _seats.Values)
        {
            if (seat.AccountId == accountId)
            {
                _ = _seats.Remove(seat.ConnectionId);
                return;
            }
        }
    }
}
