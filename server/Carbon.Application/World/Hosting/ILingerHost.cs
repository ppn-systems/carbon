// Copyright (c) 2026 PPN Systems. All rights reserved.

using Carbon.Application.World.Players;

namespace Carbon.Application.World.Hosting;

/// <summary>What the linger of ADR-124 needs from the world around it. Called under the world lock.</summary>
internal interface ILingerHost
{
    /// <summary>Cuts the player off from <paramref name="connectionId"/> while it is still registered under it.</summary>
    void Detach(PlayerState state, ulong connectionId, ulong lingerId);

    /// <summary>Saves the player and takes them out of the world.</summary>
    void Remove(ulong connectionId);
}
