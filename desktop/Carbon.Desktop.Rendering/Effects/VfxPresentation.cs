// Copyright (c) 2026 PPN Systems. All rights reserved.

namespace Carbon.Desktop.Rendering.Effects;

/// <summary>What the player's settings and the frame ask of the sprite effects.</summary>
/// <param name="ReduceFlashes">Whether bright effects are softened.</param>
/// <param name="ArtPixel">One art pixel in world units, or zero without pixel art (Low, or pixel art off).</param>
internal readonly record struct VfxPresentation(bool ReduceFlashes, float ArtPixel)
{
    /// <summary>Opacity of an additive sheet under <see cref="ReduceFlashes"/>.</summary>
    public const float ReducedAdditiveOpacity = 0.45f;

    /// <summary>Gets whether effects hold their shape and only fade. Off until the setting exists (prompt 138).</summary>
    public static bool ReduceMotion => false;

    /// <summary>Gets the opacity a sheet is drawn at.</summary>
    public float Opacity(bool additive) => additive && this.ReduceFlashes ? ReducedAdditiveOpacity : 1f;
}
