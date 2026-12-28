// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;

namespace Carbon.Abstractions.Identity;

/// <summary>The places the guests of a local world have. A public server and the owner of a world take none.</summary>
public interface IGuestSeats
{
    /// <summary>Takes a place for the account signed in on <paramref name="connectionId"/>.</summary>
    SeatOutcome TrySeat(ulong connectionId, Guid accountId, string username, string? address);

    /// <summary>Gives the place of <paramref name="connectionId"/> up, when it has one.</summary>
    void Leave(ulong connectionId);
}
