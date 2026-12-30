// Copyright (c) 2026 PPN Systems. All rights reserved.

using Carbon.Application.World.Players;

namespace Carbon.Application.World.Needs;

/// <summary>
/// What a feature outside the needs hands to <see cref="BlowInterruption"/>: something of it that a blow breaks off. The soak
/// eases needs, so the needs cannot name it. Call under the world lock.
/// </summary>
internal interface IBlowBreaks
{
    /// <summary>Breaks off what the player was doing.</summary>
    void BreakLocked(PlayerState victim);
}
