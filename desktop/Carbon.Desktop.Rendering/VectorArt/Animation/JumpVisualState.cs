// Copyright (c) 2026 PPN Systems. All rights reserved.

namespace Carbon.Desktop.Rendering.VectorArt.Animation;

/// <summary>
/// Per-frame jump visual dynamics driving squash-and-stretch and articulated mid-air rig poses (zero allocation).
/// </summary>
/// <param name="HeightRatio">Normalized airborne height above ground (<c>[0..1+]</c>).</param>
/// <param name="VerticalVelocityNorm">Smoothed normalized vertical speed (<c>&gt; 0</c> rising, <c>&lt; 0</c> falling).</param>
/// <param name="LandingSquash">Damped landing impact compression envelope (<c>[0..1]</c>).</param>
/// <param name="SuppressArmPose">When <see langword="true"/>, keeps arm/body bones untouched for active combat swings.</param>
public readonly record struct JumpVisualState(
    float HeightRatio,
    float VerticalVelocityNorm,
    float LandingSquash,
    bool SuppressArmPose)
{
    /// <summary>Gets whether any squash/stretch or airborne pose blending is active.</summary>
    public bool IsActive => this.HeightRatio > 0.005f || this.LandingSquash > 0.005f;
}
