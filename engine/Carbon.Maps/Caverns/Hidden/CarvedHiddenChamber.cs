// Copyright (c) 2026 PPN Systems. All rights reserved.

using System.Collections.Generic;
using System.Collections.Immutable;

namespace Carbon.Maps.Caverns.Hidden;

/// <summary>A chamber just opened on a floor: its shape, where its mouth is, and its tiles from the pocket's corner.</summary>
internal readonly record struct CarvedHiddenChamber(
    HiddenChamberPlan Shape,
    (int X, int Y) Front,
    (int X, int Y) Inward,
    ImmutableArray<(int X, int Y)> Wall,
    List<(int X, int Y)> Behind)
{
    /// <summary>Gets the tile u across and v into the rock from the mouth.</summary>
    public (int X, int Y) At(int u, int v) => HiddenChamberCarver.At(this.Front, this.Inward, u, v);
}
