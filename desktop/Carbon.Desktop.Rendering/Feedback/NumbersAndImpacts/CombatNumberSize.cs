// Copyright (c) 2026 PPN Systems. All rights reserved.

namespace Carbon.Desktop.Rendering.Feedback.NumbersAndImpacts;

/// <summary>The sizes a floating text is written in, each with a face baked at that size.</summary>
internal enum CombatNumberSize : byte
{
    /// <summary>16 units: experience and the pulses of a status effect.</summary>
    Small,

    /// <summary>24 units: damage dealt and taken, heals and words.</summary>
    Medium,

    /// <summary>40 units: a critical hit.</summary>
    Large,
}
