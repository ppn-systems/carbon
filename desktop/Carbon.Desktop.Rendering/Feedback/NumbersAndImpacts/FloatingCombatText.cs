// Copyright (c) 2026 PPN Systems. All rights reserved.

using System.Numerics;
using Carbon.Graphics.Batching.Common;

namespace Carbon.Desktop.Rendering.Feedback.NumbersAndImpacts;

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
/// <param name="Summed">Whether later hits add into it; a word label stands for itself.</param>
/// <param name="Lift">How far in layout units it starts above its place, over the numbers it joined (zero or less).</param>
/// <param name="OnHero">Whether it is about the hero.</param>
/// <param name="Stand">How <paramref name="Position"/> stands to the figure.</param>
internal readonly record struct FloatingCombatText(
    Vector2 Position,
    string Text,
    ColorRgba Color,
    CombatTextKind Kind,
    float Side = 1f,
    float Amount = 0f,
    ulong TargetNetworkId = 0UL,
    ushort StatusEffectId = 0,
    float Age = 0f,
    float Lift = 0f,
    bool Summed = false,
    bool OnHero = false,
    NumberStand Stand = NumberStand.Unplaced);
