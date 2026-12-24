// Copyright (c) 2026 PPN Systems. All rights reserved.

using Carbon.Application.World.Players;

namespace Carbon.Application.World.Hosting;

/// <summary>Says whether a player rides a mount.</summary>
internal interface IRiders
{
    /// <summary>Gets whether <paramref name="state"/> is in the saddle. Call under the world lock.</summary>
    bool IsRiding(PlayerState state);
}
