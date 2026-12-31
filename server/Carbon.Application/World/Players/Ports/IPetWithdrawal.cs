// Copyright (c) 2026 PPN Systems. All rights reserved.

namespace Carbon.Application.World.Players.Ports;

/// <summary>A player's pet in the world. Call under the world lock.</summary>
internal interface IPetWithdrawal
{
    /// <summary>Takes the pet out of the world.</summary>
    void RemoveLocked(PlayerState owner);
}
