// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Numerics;
using Carbon.Application.World.Combat;
using Carbon.Contracts.Common;
using Carbon.Economy.Fishing;
using Carbon.Maps.Biomes;
using Carbon.Maps.Hydrology;
using Carbon.Maps.Streaming;

namespace Carbon.Application.World.Fishing;

/// <summary>Where a float may land: water within reach, with a clear line of sight to it.</summary>
internal sealed class CastTarget(ChunkWorld2D chunkWorld, CombatService combat, float tileSize)
{
    /// <summary>The answer to a cast from <paramref name="from"/> at this tile.</summary>
    public OpStatus JudgeLocked(FishingTable table, Vector2 from, int tileX, int tileY)
    {
        Vector2 target = new((tileX + 0.5f) * tileSize, (tileY + 0.5f) * tileSize);
        if (!table.IsInReach(from, target, tileSize))
        {
            return OpStatus.OutOfRange;
        }

        if (chunkWorld.GetWaterTierAt(tileX, tileY) == WaterDepthTier.Dry)
        {
            return OpStatus.Invalid;
        }

        return this.HasSightLocked(from, target) ? OpStatus.Ok : OpStatus.OutOfRange;
    }

    /// <summary>The biome under the fisher's feet, which decides what can bite.</summary>
    public BiomeKind BiomeUnder(Vector2 position) =>
        chunkWorld.GetTileAtWorld((int)MathF.Floor(position.X / tileSize), (int)MathF.Floor(position.Y / tileSize)).Biome;

    // Walls, cliffs and trees between the fisher and the water's edge block a cast, with the one line-of-sight rule combat
    // uses. Past the edge only a building or solid land does: deep water blocks movement, not a thrown line.
    private bool HasSightLocked(Vector2 from, Vector2 to)
    {
        float distance = Vector2.Distance(from, to);
        int steps = (int)MathF.Ceiling(distance / (tileSize * 0.25f));
        bool overWater = false;
        for (int i = 0; i <= steps; i++)
        {
            Vector2 point = Vector2.Lerp(from, to, steps == 0 ? 1f : (float)i / steps);
            int x = (int)MathF.Floor(point.X / tileSize);
            int y = (int)MathF.Floor(point.Y / tileSize);
            bool water = WaterWading.IsWater(chunkWorld.GetTileAtWorld(x, y).Biome);
            if (!overWater && water)
            {
                overWater = true;
                if (!combat.HasLineOfSight(from, point))
                {
                    return false;
                }
            }

            if (overWater && (chunkWorld.Buildings.IsSolidAt(x, y) || (!water && chunkWorld.GetTileAtWorld(x, y).IsSolid)))
            {
                return false;
            }
        }

        return true;
    }
}
