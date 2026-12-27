// Copyright (c) 2026 PPN Systems. All rights reserved.

namespace Carbon.Contracts.Social.Parties;

/// <summary>What a party ping says about its tile (ADR-122 D4).</summary>
public enum PartyPingKind : byte
{
    /// <summary>No kind (invalid on the wire).</summary>
    None = 0,

    /// <summary>Go here.</summary>
    Go = 1,

    /// <summary>Danger here.</summary>
    Danger = 2,

    /// <summary>Loot here.</summary>
    Loot = 3,
}
