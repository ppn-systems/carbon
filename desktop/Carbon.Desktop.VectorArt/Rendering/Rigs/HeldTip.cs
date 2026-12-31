// Copyright (c) 2026 PPN Systems. All rights reserved.

using System.Numerics;

namespace Carbon.Desktop.VectorArt.Rendering.Rigs;

/// <summary>
/// Takes down where the tip of a held item was drawn, for whoever hangs something from it. One is kept and reused, so
/// asking costs no allocation.
/// </summary>
public sealed class HeldTip
{
    /// <summary>Gets the tip of the last figure drawn, or <see langword="null"/> when it showed no item.</summary>
    public Vector2? Position { get; internal set; }
}
