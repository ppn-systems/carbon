// Copyright (c) 2026 PPN Systems. All rights reserved.

using Carbon.Application.World.Players;

namespace Carbon.Application.World.Death;

/// <summary>
/// What an arena hands to <see cref="FallSettlement"/>: a fall there is the arena's to settle. The arenas raise the fallen
/// through death's own services, so death cannot name them. Call under the world lock.
/// </summary>
internal interface IArenaFalls
{
    /// <summary>Settles the fall of a player in the arena.</summary>
    void FallLocked(PlayerState victim);
}
