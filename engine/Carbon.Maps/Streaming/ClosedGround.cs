// Copyright (c) 2026 PPN Systems. All rights reserved.

using Carbon.Maps.Biomes;
using Carbon.Maps.Data;
using Carbon.Maps.Hydrology;
using Carbon.Physics.Obstacles;

namespace Carbon.Maps.Streaming;

/// <summary>Which ground is a wall to a body by what it is, whatever it stands beside.</summary>
internal static class ClosedGround
{
    /// <summary>
    /// Gets whether <paramref name="tile"/> is closed to a collider with <paramref name="terrainMask"/>: a water creature
    /// to all but its own water, anyone else to solid ground it neither swims in, wades into as lava nor crosses on a deck.
    /// </summary>
    /// <param name="tile">The tile.</param>
    /// <param name="hasDeck">Whether a deck on the tile carries this body.</param>
    /// <param name="terrainMask">The collider's collision mask.</param>
    public static bool Closes(in MapTile tile, bool hasDeck, uint terrainMask)
    {
        // Asked of every tile a ray crosses: dry open ground answers before the water is looked at.
        bool waterBound = TerrainMask.IsWaterBound(terrainMask);
        if (!waterBound && (!tile.IsSolid || hasDeck))
        {
            return false;
        }

        if (TerrainMask.EntersLava(terrainMask) && BiomeLand.IsLava(in tile))
        {
            return false;
        }

        return !(WaterWading.IsWater(tile.Biome) && TerrainMask.AllowsWaterTier(terrainMask, (int)WaterDepth.TierOf(tile)));
    }
}
