// Copyright (c) 2026 PPN Systems. All rights reserved.

namespace Carbon.Maps.Building;

/// <summary>What a tile says to a charge that would be set down on it (ADR-229 D1, D2).</summary>
public enum ChargeSpot
{
    /// <summary>The charge can lie there.</summary>
    Free,

    /// <summary>Further from the hero than the charge is set down.</summary>
    TooFar,

    /// <summary>No ground a hero can stand on, or something solid stands there.</summary>
    Taken,

    /// <summary>A wall, rock or step lies between the hero and the tile.</summary>
    Hidden,
}
