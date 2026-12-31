// Copyright (c) 2026 PPN Systems. All rights reserved.

namespace Carbon.Application.World.Players.Ports;

/// <summary>The gold a full wallet left waiting. Call under the world lock.</summary>
internal interface IKeptGold
{
    /// <summary>Gives an arrived player what waits for them.</summary>
    void Restore(PlayerState state);
}
