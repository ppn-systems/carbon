// Copyright (c) 2026 PPN Systems. All rights reserved.

namespace Carbon.Maps.Building.Beds;

/// <summary>What a search for a bed found.</summary>
public enum BedChoiceKind : byte
{
    /// <summary>No bed is within reach.</summary>
    None = 0,

    /// <summary>A bed nobody lies in.</summary>
    Free = 1,

    /// <summary>Only beds somebody else lies in.</summary>
    Taken = 2,
}
