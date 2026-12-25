// Copyright (c) 2026 PPN Systems. All rights reserved.

using Carbon.Maps.Topography;

namespace Carbon.Desktop.Rendering.World.Terrain.Cliffs;

/// <summary>What the heights around a tile make of its drop.</summary>
internal static class CliffShape
{
    /// <summary>Gets whether the drop of (lx, ly) is one slanted face (<see cref="ChamferRule"/>).</summary>
    public static bool IsChamfered(CliffBaker.ISurroundings around, int lx, int ly) => ChamferRule.TryGet(
        around.TileAt(lx, ly).HeightLevel,
        around.TileAt(lx, ly - 1).HeightLevel,
        around.TileAt(lx + 1, ly).HeightLevel,
        around.TileAt(lx, ly + 1).HeightLevel,
        around.TileAt(lx - 1, ly).HeightLevel,
        out _,
        out _);

    /// <summary>
    /// Gets whether (lx, ly) stands at least <paramref name="height"/> tall and shows a ledge side towards
    /// <paramref name="across"/> (-1 west, +1 east). A chamfered tile has a slope instead, which starts where the face
    /// above ends and needs no corner.
    /// </summary>
    public static bool HasStraightSide(CliffBaker.ISurroundings around, int lx, int ly, byte height, int across)
    {
        byte own = around.TileAt(lx, ly).HeightLevel;
        return own >= height && around.TileAt(lx + across, ly).HeightLevel < own && !IsChamfered(around, lx, ly);
    }
}
