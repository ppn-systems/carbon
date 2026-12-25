// Copyright (c) 2026 PPN Systems. All rights reserved.

namespace Carbon.Economy.Settlements;

/// <summary>How the tile of a <see cref="SettlementPost"/> is found.</summary>
public enum PostPlace : byte
{
    /// <summary>At the NPC spot of a village building, or at the fallback; nobody stands on ground that cannot be stood on.</summary>
    AtBuilding = 0,

    /// <summary>On the first free tile beside the settlement's keeper, its first post.</summary>
    BesideKeeper = 1,

    /// <summary>On the first free tile beside the post's own tile.</summary>
    BesideTile = 2,

    /// <summary>On the post's own tile, whatever stands there.</summary>
    AtTile = 3,
}
