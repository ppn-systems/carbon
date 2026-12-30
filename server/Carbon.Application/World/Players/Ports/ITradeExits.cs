// Copyright (c) 2026 PPN Systems. All rights reserved.

namespace Carbon.Application.World.Players.Ports;

/// <summary>How a trade ends for a player who leaves it. Call under the world lock.</summary>
internal interface ITradeExits
{
    /// <summary>Takes the connection out of its trade.</summary>
    void RemovePlayerLocked(ulong connectionId);
}
