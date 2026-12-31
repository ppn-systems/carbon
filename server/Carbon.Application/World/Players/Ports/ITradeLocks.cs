// Copyright (c) 2026 PPN Systems. All rights reserved.

namespace Carbon.Application.World.Players.Ports;

/// <summary>What a trade holds of a player's bag. Call under the world lock.</summary>
internal interface ITradeLocks
{
    /// <summary>Gets whether a trade has frozen the bag.</summary>
    bool IsBagFrozen(ulong connectionId);

    /// <summary>Gets whether the connection is in a trade.</summary>
    bool IsTrading(ulong connectionId);
}
