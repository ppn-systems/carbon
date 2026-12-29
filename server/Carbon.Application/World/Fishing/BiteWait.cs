// Copyright (c) 2026 PPN Systems. All rights reserved.

using System.Numerics;
using Carbon.Application.World.Weather;
using Carbon.Economy.Fishing;
using Carbon.Primitives.Random;

namespace Carbon.Application.World.Fishing;

/// <summary>How long a cast waits for its bite, shorter in the rain under an open sky (ADR-091 D3).</summary>
internal sealed class BiteWait(FishingRolls rolls, Rain rain, float rainWaitMultiplier, ushort tickRate)
{
    public ulong RollLocked(in FishingRod rod, in FishingBait bait, ulong ownerId, Vector2 position)
    {
        DeterministicRandom random = rolls.NextLocked(rolls.Key, ownerId);
        bool inRain = rain.FallsAt(position);
        return FishingTable.RollWaitTicks(in rod, inRain, rainWaitMultiplier, tickRate, ref random, bait.WaitMultiplier);
    }
}
