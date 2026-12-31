// Copyright (c) 2026 PPN Systems. All rights reserved.

namespace Carbon.Application.World.Players.Ports;

/// <summary>What a connection was looking into, as its release forgets it. Call under the world lock.</summary>
internal interface IContainerViews
{
    /// <summary>Forgets what the connection had open.</summary>
    void Remove(ulong connectionId);
}
