// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Numerics;

namespace Carbon.Desktop.Rendering.VectorArt.Items;

/// <summary>
/// A diagonal band of light crossing an item's design space (<c>[-10..10]</c>, bottom-left to top-right) at
/// <see cref="Position"/> (<c>0</c> = before the item, <c>1</c> = past it). Each shape is lifted by its distance to the
/// band (<see cref="LiftAt"/>), so the forge sheen travels across the item itself instead of over the slot.
/// </summary>
/// <param name="Position">Band position, <c>0..1</c> across the item; outside that range nothing is lit.</param>
/// <param name="Strength">Peak lift toward white at the band centre.</param>
/// <param name="Width">Half width of the band in design units.</param>
internal readonly record struct ItemLightSweep(float Position, float Strength, float Width)
{
    // Projection of a design point onto the sweep axis (x - y): the art spans roughly [-20, 20] along it.
    private const float AxisSpan = 20f;

    /// <summary>Gets whether the band currently lights anything.</summary>
    public bool IsActive => this.Strength > 0f && this.Position > -0.2f && this.Position < 1.2f;

    /// <summary>Returns the lift toward white of a shape anchored at <paramref name="designPoint"/>.</summary>
    /// <param name="designPoint">Shape anchor in design units.</param>
    /// <returns>Lift in <c>0..</c><see cref="Strength"/>.</returns>
    public float LiftAt(Vector2 designPoint)
    {
        float along = (designPoint.X - designPoint.Y + AxisSpan) / (2f * AxisSpan);
        float centre = (this.Position * 1.4f) - 0.2f;
        float d = MathF.Abs(along - centre) * 2f * AxisSpan;
        return d >= this.Width ? 0f : this.Strength * (1f - (d / this.Width));
    }
}
