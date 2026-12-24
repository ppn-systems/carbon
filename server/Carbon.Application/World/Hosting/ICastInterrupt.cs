// Copyright (c) 2026 PPN Systems. All rights reserved.

using Carbon.Application.World.Players;

namespace Carbon.Application.World.Hosting;

/// <summary>Ends a player's fishing cast when they turn to something else.</summary>
internal interface ICastInterrupt
{
    /// <summary>Cancels the cast of <paramref name="state"/>, if any. Call under the world lock.</summary>
    void CancelCast(PlayerState state);
}
