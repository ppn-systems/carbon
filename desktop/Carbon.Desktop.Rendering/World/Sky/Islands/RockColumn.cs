// Copyright (c) 2026 PPN Systems. All rights reserved.

namespace Carbon.Desktop.Rendering.World.Sky.Islands;

/// <summary>
/// The rock under one column of art pixels of the rim: where each of its three steps ends, in art pixels below the
/// lip, and where the column stands across each step's block, 0 at the block's left side to 1 at its right.
/// </summary>
internal readonly record struct RockColumn(int First, int Second, int Third, float AcrossFirst, float AcrossSecond, float AcrossThird)
{
    /// <summary>Gets how far down the rock reaches.</summary>
    public int Depth => this.Third;
}
