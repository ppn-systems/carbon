// Copyright (c) 2026 PPN Systems. All rights reserved.

namespace Carbon.Desktop.Rendering.VectorArt.Animation;

/// <summary>
/// Spring settings of one secondary-motion bone (<c>"secondary": {"cape": {...}, "tail": {...}}</c> in a rig file).
/// </summary>
/// <param name="Stiffness">Spring stiffness (1/s²); higher snaps back faster.</param>
/// <param name="Damping">Damping (1/s); <c>2·√stiffness</c> is critical, lower overshoots.</param>
/// <param name="VelocityGain">Radians of lag per world unit per second of forward speed (the sign picks the swing side).</param>
public readonly record struct SecondaryMotionConfig(float Stiffness, float Damping, float VelocityGain)
{
    /// <summary>Gets whether the bone has a spring.</summary>
    public bool IsEnabled => this.Stiffness > 0f;
}
