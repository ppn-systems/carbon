// Copyright (c) 2026 PPN Systems. All rights reserved.

namespace Carbon.Desktop.Rendering.World.Terrain.Roofs;

/// <summary>
/// The quads of one house, shared among its rooms: half of the budget evenly, so a closet keeps the rows of its roof,
/// and half by floor, so a hall beside closets keeps its own.
/// </summary>
internal static class QuadBudget
{
    /// <summary>UI: most quads one visible house may cost.</summary>
    internal const int PerHouse = 500;

    public static int Share(int rooms, int roomTiles, int houseTiles)
    {
        int evenly = PerHouse / (2 * rooms);
        return evenly + ((PerHouse - (evenly * rooms)) * roomTiles / houseTiles);
    }
}
