// Copyright (c) 2026 PPN Systems. All rights reserved.

namespace Carbon.Desktop.Abstractions.World.Combat;

/// <summary>What a monster's strike bursts into, where it falls (ADR-158).</summary>
public enum StrikeBurst : byte
{
    /// <summary>Nothing of its own: a swing, a leap and a thrown shot are seen in the pose and the sheet.</summary>
    None = 0,

    /// <summary>The ground broken all round the feet of a slam, as wide as the slam.</summary>
    Ground = 1,

    /// <summary>A spell leaving the caster's hands.</summary>
    Hands = 2,

    /// <summary>An arrow leaving a bow.</summary>
    Bow = 3,
}
