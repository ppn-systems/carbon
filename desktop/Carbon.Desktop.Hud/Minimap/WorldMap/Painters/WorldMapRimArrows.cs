// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Numerics;
using Carbon.Desktop.Hud.Minimap.WorldMap.Marks;

namespace Carbon.Desktop.Hud.Minimap.WorldMap.Painters;

/// <summary>
/// The arrows on the rim of the plot for what one looks for beyond it: the hero, the party, the pin or death mark one is led
/// to and the quest's goal. The collector says which mark that is; this class says where its arrow goes and points.
/// </summary>
internal static class WorldMapRimArrows
{
    /// <summary>The length from the middle of an arrow to its tip; the hero's is the larger.</summary>
    public const float Size = 10f;

    private const float Inset = 16f;

    /// <summary>Adds <paramref name="beyond"/>, placed where it truly is off the plot, as an arrow on the rim toward it.</summary>
    public static void Add(MapMarkList list, in MapMark beyond, in WorldMapPlot plot)
    {
        ArgumentNullException.ThrowIfNull(list);
        Vector2 rim = WorldMapRim.Clamp(in plot, beyond.Position, Inset);
        list.Add(beyond with { Position = rim, Direction = beyond.Position - rim });
    }
}
