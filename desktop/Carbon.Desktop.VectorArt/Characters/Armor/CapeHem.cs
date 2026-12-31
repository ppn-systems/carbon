// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Numerics;

namespace Carbon.Desktop.VectorArt.Characters.Armor;

/// <summary>
/// The hem of a cape, from its left end through its middle to its right end, in design units. A cape in two tails has
/// its notch for a middle, and each tail runs from its outer end to its tip beside the notch.
/// </summary>
internal readonly record struct CapeHem(Vector2 Left, Vector2 Middle, Vector2 Right)
{
    /// <summary>Gets the inner end of the left tail of a cape in two tails.</summary>
    public Vector2 LeftTip { get; init; }

    /// <summary>Gets the inner end of the right tail of a cape in two tails.</summary>
    public Vector2 RightTip { get; init; }

    /// <summary>Gets the point <paramref name="share"/> of the way along the hem, from the left end.</summary>
    public Vector2 At(float share) => share < 0.5f
        ? Vector2.Lerp(this.Left, this.Middle, Math.Clamp(share * 2f, 0f, 1f))
        : Vector2.Lerp(this.Middle, this.Right, Math.Clamp((share - 0.5f) * 2f, 0f, 1f));

    /// <summary>Gets how far the hem reaches from end to end.</summary>
    public float Length => Vector2.Distance(this.Left, this.Middle) + Vector2.Distance(this.Middle, this.Right);
}
