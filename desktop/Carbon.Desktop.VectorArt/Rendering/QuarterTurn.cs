// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Numerics;

namespace Carbon.Desktop.VectorArt.Rendering;

/// <summary>
/// A turn by whole quarters, clockwise on the screen. It takes what lies on the pixel grid back onto it, so a picture
/// drawn upright keeps its crisp pixels when its figure lies down.
/// </summary>
/// <param name="Count">How many quarters, 0 to 3.</param>
internal readonly record struct QuarterTurn(int Count)
{
    private const float Quarter = MathF.PI / 2f;

    /// <summary>Gets the turn nearest to <paramref name="radians"/>.</summary>
    /// <param name="radians">The angle.</param>
    /// <param name="rest">What of the angle the quarters leave over, within an eighth of a turn either way.</param>
    public static QuarterTurn Nearest(float radians, out float rest)
    {
        int quarters = (int)MathF.Round(radians / Quarter);
        rest = radians - (quarters * Quarter);
        return new QuarterTurn(quarters & 3);
    }

    /// <summary>Returns <paramref name="offset"/> turned about the origin.</summary>
    public Vector2 Apply(Vector2 offset) => this.Count switch
    {
        1 => new Vector2(-offset.Y, offset.X),
        2 => -offset,
        3 => new Vector2(offset.Y, -offset.X),
        _ => offset,
    };
}
