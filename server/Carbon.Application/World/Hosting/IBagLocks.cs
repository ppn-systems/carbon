// Copyright (c) 2026 PPN Systems. All rights reserved.

namespace Carbon.Application.World.Hosting;

/// <summary>Tells whether a player's bag is frozen by a trade or a pending write. Call under the world lock.</summary>
internal interface IBagLocks
{
    bool IsBagLocked(ulong connectionId);
}
