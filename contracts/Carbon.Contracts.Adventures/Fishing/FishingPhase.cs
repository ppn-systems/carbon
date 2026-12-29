// Copyright (c) 2026 PPN Systems. All rights reserved.

using Carbon.Contracts.Adventures.Fishing.S2C;

namespace Carbon.Contracts.Adventures.Fishing;

/// <summary>State of a player's own cast, as <see cref="FishingChangedEvent"/> reports it (ADR-083).</summary>
public enum FishingPhase : byte
{
    /// <summary>No cast.</summary>
    None = 0,

    /// <summary>The float is in the water and nothing has bitten.</summary>
    Waiting = 1,

    /// <summary>A fish is on the hook: reel now.</summary>
    Bite = 2,

    /// <summary>The cast ended with a fish.</summary>
    Caught = 3,

    /// <summary>The cast ended without a fish: reeled too early, or too late.</summary>
    Missed = 4,

    /// <summary>The cast was broken off: the player moved, changed item, was hit, died or started a trade.</summary>
    Cancelled = 5,

    /// <summary>The strike was in time and the contest runs (ADR-208).</summary>
    Fighting = 6,

    /// <summary>The cast ended without a fish: it won the contest.</summary>
    Lost = 7,
}
