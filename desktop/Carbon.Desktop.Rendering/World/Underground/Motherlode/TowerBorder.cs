// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;

namespace Carbon.Desktop.Rendering.World.Underground.Motherlode;

/// <summary>How richly the border of a tower floor is cut: one step more with every band of five floors.</summary>
internal static class TowerBorder
{
    /// <summary>The richest border.</summary>
    public const int Richest = 4;

    /// <summary>Gets the band of a floor from 1: 0 for the first five, up to <see cref="Richest"/>.</summary>
    public static int BandOf(int floor) => Math.Clamp((Math.Max(1, floor) - 1) / 5, 0, Richest);
}
