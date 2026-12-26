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

        if (chunkWorld.Water.GetWaterTierAt(tileX, tileY) == WaterDepthTier.Dry)
        {
            return OpStatus.Invalid;
        }

        // A cast is judged by sight alone (ADR-144): water hides nothing, a wall, a cliff or a tree on an islet does.
        return combat.HasLineOfSight(from, target) ? OpStatus.Ok : OpStatus.OutOfRange;
    }

    /// <summary>The biome under the fisher's feet, which decides what can bite.</summary>
    public BiomeKind BiomeUnder(Vector2 position) =>
        chunkWorld.Chunks.LoadTile((int)MathF.Floor(position.X / tileSize), (int)MathF.Floor(position.Y / tileSize)).Biome;
}
