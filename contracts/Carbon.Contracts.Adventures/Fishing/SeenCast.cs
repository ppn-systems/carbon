// Copyright (c) 2026 PPN Systems. All rights reserved.

using Carbon.Contracts.Adventures.Fishing.S2C;

namespace Carbon.Contracts.Adventures.Fishing;

/// <summary>
/// What others see of a player's cast, as <see cref="AnglerSeenEvent"/> reports it (ADR-153). No value says that a fish
/// has bitten while the angler can still reel.
/// </summary>
public enum SeenCast : byte
{
    /// <summary>Nothing of a cast.</summary>
    None = 0,

    /// <summary>The line was thrown this moment.</summary>
    Thrown = 1,

    /// <summary>The line was already out when its angler came into view.</summary>
    Lying = 2,

    /// <summary>It ended with a fish.</summary>
    Landed = 3,

    /// <summary>It was reeled in before anything bit.</summary>
    Empty = 4,

    /// <summary>A fish bit and got away.</summary>
    GotAway = 5,

    /// <summary>It was broken off.</summary>
    CalledOff = 6,

    /// <summary>The angler struck in time and fights the fish (ADR-208 D10).</summary>
    Fighting = 7,
}
