// Copyright (c) 2026 PPN Systems. All rights reserved.

namespace Carbon.Economy.Treasure;

/// <summary>What a finished dig tells the digger (ADR-088 D2).</summary>
public enum DigFinding : byte
{
    /// <summary>The treasure lies here.</summary>
    Found,

    /// <summary>A few steps away.</summary>
    VeryNear,

    /// <summary>Not far.</summary>
    Near,

    /// <summary>Elsewhere in the circle, or outside it.</summary>
    Far,
}
