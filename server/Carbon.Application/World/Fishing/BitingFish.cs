// Copyright (c) 2026 PPN Systems. All rights reserved.

using System.Numerics;
using Carbon.Application.World.Hosting;
using Carbon.Application.World.Players;
using Carbon.Economy.Fishing;
using Carbon.Maps.Streaming;
using Carbon.Primitives.Random;

namespace Carbon.Application.World.Fishing;

/// <summary>Which fish took the bait: by the water under the float, the hour, the biome and the rod.</summary>
internal sealed class BitingFish(
    FishingRolls rolls,
    WorldTables tables,
    WorldEnvironmentState environment,
    ChunkWorld2D chunkWorld,
    IWorldClock clock,
    float tileSize,
    ushort tickRate)
{
    /// <summary>The fish on the fisher's line, or <c>0</c> when the water changed under the float (a bridge, a filled tile).</summary>
    public uint RollLocked(PlayerState state)
    {
        FishingLine line = state.Fishing;
        FishingTable table = tables.Economy!.Fishing!;
        _ = table.TryGetRod(line.RodItemId, out FishingRod rod);
        DeterministicRandom random = rolls.NextLocked(rolls.Key, state.Session.PlayerNetworkId);
        int hour = (int)environment.ComputeTimeOfDayHours(clock.CurrentTick, tickRate) % 24;
        Vector2 floating = new((line.TileX + 0.5f) * tileSize, (line.TileY + 0.5f) * tileSize);
        return table.RollFish(chunkWorld.GetWaterTierAt(floating), hour, line.Biome, rod.Rank, ref random);
    }
}
