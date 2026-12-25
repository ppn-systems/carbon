// Copyright (c) 2026 PPN Systems. All rights reserved.

namespace Carbon.Graphics.Batching;

/// <summary>
/// Specifies the order a <see cref="Sprites.SpriteBatch"/> draws its sprites in.
/// </summary>
public enum DepthSortMode
{
    /// <summary>
    /// Objects are drawn in the order they were submitted.
    /// </summary>
    Immediate = 0,

    /// <summary>
    /// Objects are sorted using their Y-axis position for top-down and 2.5D perspective layering.
    /// </summary>
    YSorted = 2
}
