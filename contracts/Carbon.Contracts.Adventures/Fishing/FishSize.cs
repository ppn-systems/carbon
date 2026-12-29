// Copyright (c) 2026 PPN Systems. All rights reserved.

namespace Carbon.Contracts.Adventures.Fishing;

/// <summary>How big a catch is for its species (ADR-209). The weight's class, raised by one for a perfect contest.</summary>
public enum FishSize : byte
{
    /// <summary>No fish: nothing caught, or rubbish.</summary>
    None = 0,

    /// <summary>The light end of the species.</summary>
    Small = 1,

    /// <summary>A usual one.</summary>
    Common = 2,

    /// <summary>A heavy one.</summary>
    Large = 3,

    /// <summary>One seen rarely.</summary>
    Giant = 4,
}
