// Copyright (c) 2026 PPN Systems. All rights reserved.

using Carbon.Maps.Biomes;
using Carbon.Maps.Data;

namespace Carbon.App.Rendering.Common;

/// <summary>Which tile is the solid rock of the underground.</summary>
internal static class CavernRock
{
    /// <summary>Gets whether a tile is the solid rock of the underground.</summary>
    public static bool IsRock(in MapTile tile) => tile.IsSolid && BiomeLand.IsUnderground(tile.Biome) && !BiomeLand.IsLava(in tile);
}
