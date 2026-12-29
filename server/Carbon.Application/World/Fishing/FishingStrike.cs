// Copyright (c) 2026 PPN Systems. All rights reserved.

using Carbon.Application.World.Hosting;
using Carbon.Application.World.Players;
using Carbon.Contracts.Adventures.Fishing;
using Carbon.Economy.Fishing;
using Carbon.Primitives.Random;
using Carbon.Simulation.Fishing;

namespace Carbon.Application.World.Fishing;

/// <summary>A strike in time (ADR-208 D1): the species is rolled, stays here, and its contest begins.</summary>
internal sealed class FishingStrike(BitingFish biting, FishingRolls rolls, WorldTables tables, FishingLines lines, LineNews news, IWorldClock clock)
{
    public void StrikeLocked(PlayerState state)
    {
        uint fishId = biting.RollLocked(state);
        if (fishId == 0U)
        {
            lines.EndLocked(state, FishingPhase.Cancelled);
            return;
        }

        FishingTable table = tables.Fishing!;
        ref FishingLine line = ref state.Fishing;
        _ = table.TryGetRod(line.RodItemId, out FishingRod rod);
        _ = table.TryGetFish(fishId, out FishSpec fish);
        DeterministicRandom random = rolls.NextLocked(rolls.Key, state.Session.PlayerNetworkId);
        FishFightSetup setup = FishFightPath.Draw(table, in rod, in fish, ref random);

        line.Phase = FishingPhase.Fighting;
        line.Fight = new FishFight(setup, fishId, clock.CurrentTick);
        news.StruckLocked(state, in line);
    }
}
