// Copyright (c) 2026 PPN Systems. All rights reserved.

using Carbon.Application.World.Core;
using Carbon.Application.World.Core.Time;
using Carbon.Application.World.Players;
using Carbon.Application.World.Players.Activities;
using Carbon.Contracts.Adventures.Fishing;
using Carbon.Economy.Fishing;
using Carbon.Maps.Hydrology;
using Carbon.Maps.Streaming;
using Carbon.Primitives.Random;

namespace Carbon.Application.World.Fishing;

/// <summary>What took the hook: by the water under the float, the hour, the biome, the rod and the bait.</summary>
internal sealed class BitingFish(
    FishingRolls rolls,
    WorldTables tables,
    WorldEnvironmentState environment,
    ChunkWorld2D chunkWorld,
    WorldTicks ticks)
{
    /// <summary>
    /// What is on the fisher's line. Neither fish nor rubbish when the water changed under the float (a bridge, a filled
    /// tile).
    /// </summary>
    public Hooked RollLocked(PlayerState state)
    {
        FishingLine line = state.Fishing;
        FishingTable table = tables.Fishing!;
        _ = table.TryGetRod(line.RodItemId, out FishingRod rod);
        _ = table.TryGetBait(line.BaitId, out FishingBait bait);
        DeterministicRandom random = rolls.NextLocked(rolls.Key, state.Session.PlayerNetworkId);
        WaterDepthTier tier = chunkWorld.Water.GetWaterTierAt(line.TileX, line.TileY);
        uint rubbish = table.RollRubbish(tier, in rod, ref random);
        if (rubbish != 0U)
        {
            return new Hooked(rubbish, default, FishSize.None, 0);
        }

        int hour = (int)environment.ComputeTimeOfDayHours(ticks.Now, ticks.Rate) % 24;
        uint fishId = table.RollFish(tier, hour, line.Biome, rod.Rank, ref random, bait.RareBoost);
        if (!table.TryGetFish(fishId, out FishSpec fish))
        {
            return default;
        }

        FishSize size = table.RollWeight(in fish, in rod, in bait, ref random, out int grams);
        return new Hooked(0U, table.Weighed(in fish, size, grams), size, grams);
    }
}
