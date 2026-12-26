// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Numerics;

namespace Carbon.Desktop.Rendering.Overlays;

/// <summary>
/// The UI scale of what floats over the world: lengths are in layout units and land on whole window pixels.
/// </summary>
/// <param name="Pixels">Window pixels per layout unit.</param>
internal readonly record struct OverlayScale(float Pixels)
{
    /// <summary>Gets the scale at which a unit is a pixel.</summary>
    public static OverlayScale One => new(1f);

    /// <summary>Gets a distance in whole pixels.</summary>
    public float Round(float units) => MathF.Round(units * this.Pixels);

    /// <summary>Gets the width of a line or a side in whole pixels, never less than one.</summary>
    public float Line(float units) => MathF.Max(1f, this.Round(units));

    /// <summary>Gets the whole pixels that hold a measured length.</summary>
    public float Span(float units) => MathF.Ceiling((units * this.Pixels) - 0.01f);

    /// <summary>
    /// Gets the point, in layout units, of the whole pixel nearest to (<paramref name="x"/>, <paramref name="y"/>): where
    /// text is written under the overlays' projection.
    /// </summary>
    public Vector2 Units(float x, float y) => new(MathF.Round(x) / this.Pixels, MathF.Round(y) / this.Pixels);
}
