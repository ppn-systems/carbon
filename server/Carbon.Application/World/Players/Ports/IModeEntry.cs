// Copyright (c) 2026 PPN Systems. All rights reserved.

namespace Carbon.Application.World.Players.Ports;

/// <summary>The mode a player comes into the world with. Call under the world lock.</summary>
internal interface IModeEntry
{
    /// <summary>Applies the mode the connection enters with.</summary>
    void EnterLocked(ulong connectionId, PlayerState state);
}
