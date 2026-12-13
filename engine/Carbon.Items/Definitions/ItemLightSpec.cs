// Copyright (c) 2026 PPN Systems. All rights reserved.

namespace Carbon.Items.Definitions;

/// <summary>
/// Data-driven point light emission specification for held or equipped items (e.g. torches and lanterns).
/// </summary>
/// <param name="Radius">Light radius in world units (<c>0</c> = emits no light).</param>
/// <param name="R">Red color channel (<c>0..255</c>).</param>
/// <param name="G">Green color channel (<c>0..255</c>).</param>
/// <param name="B">Blue color channel (<c>0..255</c>).</param>
/// <param name="Intensity">Light intensity multiplier (<c>&gt; 0..2</c> when <see cref="EmitsLight"/> is <see langword="true"/>).</param>
/// <param name="Flicker">Whether the light subtly flickers like an open flame.</param>
public readonly record struct ItemLightSpec(float Radius, byte R, byte G, byte B, float Intensity, bool Flicker)
{
    /// <summary>Gets a non-emitting light specification.</summary>
    public static ItemLightSpec None => default;

    /// <summary>Gets a value indicating whether this item emits light.</summary>
    public bool EmitsLight => this.Radius > 0f;
}
