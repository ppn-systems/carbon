// Copyright (c) 2026 PPN Systems. All rights reserved.

using System.Numerics;

namespace Carbon.Desktop.Rendering.Common.LightingAndWeather;

/// <summary>Where the one puddle of a square of the world lies.</summary>
/// <param name="Corner">The upper left corner of its box, on the art grid.</param>
/// <param name="Columns">How wide its box is, in art cells.</param>
/// <param name="Rows">How high its box is, in art cells.</param>
/// <param name="Seed">What makes its form its own.</param>
/// <param name="Grassy">Whether grass grows round it.</param>
internal readonly record struct PuddleSpot(Vector2 Corner, int Columns, int Rows, uint Seed, bool Grassy = false)
{
    /// <summary>The side of an art cell in world units; fixed, so that nothing crawls while the zoom eases.</summary>
    public const float Cell = 1.5f;

    /// <summary>Gets the middle of the box.</summary>
    public Vector2 Middle => this.Corner + (new Vector2(this.Columns, this.Rows) * (Cell * 0.5f));
}
