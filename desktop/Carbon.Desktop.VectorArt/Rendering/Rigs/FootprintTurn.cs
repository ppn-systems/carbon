// Copyright (c) 2026 PPN Systems. All rights reserved.

using System.Numerics;

namespace Carbon.Desktop.VectorArt.Rendering.Rigs;

/// <summary>Clockwise quarter turns of art authored over a footprint, pushed back into the positive quadrant.</summary>
/// <param name="Width">The authored width, in art units.</param>
/// <param name="Height">The authored height, in art units.</param>
/// <param name="Turns">The quarter turns, 0 to 3.</param>
public readonly record struct FootprintTurn(float Width, float Height, int Turns)
{
    /// <summary>Where the authored point <paramref name="p"/> lies after the turn.</summary>
    public Vector2 Apply(Vector2 p) => this.Turns switch
    {
        1 => new Vector2(this.Height - p.Y, p.X),
        2 => new Vector2(this.Width - p.X, this.Height - p.Y),
        3 => new Vector2(p.Y, this.Width - p.X),
        0 or _ => p,
    };
}
