// Copyright (c) 2026 PPN Systems. All rights reserved.

using System.Numerics;

namespace Carbon.Desktop.VectorArt.Rendering.Rigs;

/// <summary>
/// Takes down where the head of a figure carries what is put on it, for whoever draws that: the head hops and flattens
/// with its pose. One is kept and reused, so asking costs no allocation.
/// </summary>
/// <param name="share">How far up the rig's design height the seat lies when the figure stands still.</param>
public sealed class HeadSeat(float share)
{
    /// <summary>Gets how far up the rig's design height the seat lies when the figure stands still.</summary>
    public float Share { get; } = share;

    /// <summary>Gets the seat on the last figure drawn, or <see langword="null"/> when none was.</summary>
    public Vector2? Position { get; internal set; }

    /// <summary>Forgets the last figure.</summary>
    public void Clear() => this.Position = null;
}
