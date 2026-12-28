// Copyright (c) 2026 PPN Systems. All rights reserved.

namespace Carbon.Economy.Gems.Drilling;

/// <summary>Whether one attempt at drilling can run, and if not what is wrong or short.</summary>
public enum DrillReadiness : byte
{
    /// <summary>Everything is there.</summary>
    Ready,

    /// <summary>The slot holds no single item with a socket left to drill.</summary>
    NotDrillable,

    /// <summary>No drill bit is carried.</summary>
    ShortOfBit,

    /// <summary>The gold fee cannot be paid.</summary>
    ShortOfGold,
}
