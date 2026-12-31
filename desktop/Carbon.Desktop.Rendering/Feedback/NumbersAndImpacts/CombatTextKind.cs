// Copyright (c) 2026 PPN Systems. All rights reserved.

namespace Carbon.Desktop.Rendering.Feedback.NumbersAndImpacts;

/// <summary>What a floating text says, which decides its size and its path.</summary>
internal enum CombatTextKind : byte
{
    /// <summary>Damage dealt to somebody else.</summary>
    Dealt,

    /// <summary>Damage the own character took.</summary>
    Taken,

    /// <summary>A critical hit on somebody else.</summary>
    Crit,

    /// <summary>Health restored.</summary>
    Heal,

    /// <summary>Experience gained.</summary>
    Xp,

    /// <summary>A word or a gain: a miss, a kill, an item.</summary>
    Label,
}
