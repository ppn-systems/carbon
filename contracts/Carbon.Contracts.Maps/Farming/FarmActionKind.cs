// Copyright (c) 2026 PPN Systems. All rights reserved.

namespace Carbon.Contracts.Maps.Farming;

/// <summary>What a player does with a farm plot (ADR-103 D8).</summary>
public enum FarmActionKind : byte
{
    /// <summary>No action.</summary>
    None = 0,

    /// <summary>Plant the held seed in an empty plot.</summary>
    Plant = 1,

    /// <summary>Water a plot with the held watering can, or fill the can at a water tile.</summary>
    Water = 2,

    /// <summary>Pick a ripe crop.</summary>
    Harvest = 3,

    /// <summary>Pull up the crop with the held hoe.</summary>
    Clear = 4,
}
