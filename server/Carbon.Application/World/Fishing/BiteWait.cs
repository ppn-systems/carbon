// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Numerics;
using Carbon.Application.World.Hosting;
using Carbon.Economy.Fishing;
using Carbon.Maps.Streaming;
using Carbon.Primitives.Random;

namespace Carbon.Application.World.Fishing;

/// <summary>How long a cast waits for its bite, shorter in the rain under an open sky (ADR-091 D3).</summary>
internal sealed class BiteWait(FishingRolls rolls, ChunkWorld2D chunkWorld, IRain rain, float rainWaitMultiplier, float tileSize, ushort tickRate)
{
    public ulong RollLocked(in FishingRod rod, ulong ownerId, Vector2 position)
    {
        DeterministicRandom random = rolls.NextLocked(rolls.Key, ownerId);
        bool inRain = rain.IsRaining &&
            !chunkWorld.Buildings.Roofs.IsRoofedAt((int)MathF.Floor(position.X / tileSize), (int)MathF.Floor(position.Y / tileSize));
        return FishingTable.RollWaitTicks(in rod, inRain, rainWaitMultiplier, tickRate, ref random);
    }
}
