// Copyright (c) 2026 PPN Systems. All rights reserved.

using System.Numerics;
using Carbon.Graphics.Batching.Common;

namespace Carbon.Desktop.Rendering.World.Weathering.Trails;

/// <summary>One print in the soft ground.</summary>
/// <param name="At">Its upper left cell.</param>
/// <param name="Left">How much of its life is left, 0 to 1.</param>
/// <param name="Soil">The ground it lies in.</param>
/// <param name="Hoof">Whether a hoof made it.</param>
internal readonly record struct Print(Vector2 At, float Left, Soil Soil, bool Hoof)
{
    // What a print draws beyond its place, in world units.
    private const float Margin = 4f;

    /// <summary>Gets whether it lies on screen.</summary>
    public bool ShowsIn(in RectangleF view) =>
        this.At.X >= view.X - Margin && this.At.X <= view.X + view.Width + Margin &&
        this.At.Y >= view.Y - Margin && this.At.Y <= view.Y + view.Height + Margin;
}
