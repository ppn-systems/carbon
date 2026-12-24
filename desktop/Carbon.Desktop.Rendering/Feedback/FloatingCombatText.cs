// Copyright (c) 2026 PPN Systems. All rights reserved.

using System.Numerics;
using Carbon.Graphics.Batching.Common;

namespace Carbon.Desktop.Rendering.Feedback;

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

/// <summary>One floating text: what it says, where in the world it started and how long it has lived.</summary>
/// <param name="Position">World position it started from.</param>
/// <param name="Text">The drawn string.</param>
/// <param name="Color">Fill colour.</param>
/// <param name="Kind">Size and path.</param>
/// <param name="Side">-1 or 1: the side it drifts to.</param>
/// <param name="Amount">Sum of the hits it stands for.</param>
/// <param name="TargetNetworkId">Who was hit, or 0 when hits are never added up.</param>
/// <param name="StatusEffectId">Status effect whose pulses it sums, 0 for direct hits.</param>
/// <param name="Age">Seconds since it appeared or last took a hit.</param>
internal readonly record struct FloatingCombatText(
    Vector2 Position,
    string Text,
    ColorRgba Color,
    CombatTextKind Kind,
    float Side = 1f,
    float Amount = 0f,
    ulong TargetNetworkId = 0UL,
    ushort StatusEffectId = 0,
    float Age = 0f);
