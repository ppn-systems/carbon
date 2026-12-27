// Copyright (c) 2026 PPN Systems. All rights reserved.

namespace Carbon.Contracts.Adventures.Treasure;

/// <summary>What a <c>TreasureDig</c> asks for (ADR-088).</summary>
public enum TreasureAction : byte
{
    /// <summary>Dig where the player stands.</summary>
    Dig = 0,

    /// <summary>Give the hunt up.</summary>
    GiveUp = 1,
}
