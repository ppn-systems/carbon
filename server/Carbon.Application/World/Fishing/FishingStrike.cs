// Copyright (c) 2026 PPN Systems. All rights reserved.

using Carbon.Application.World.Core;
using Carbon.Application.World.Players;
using Carbon.Application.World.Players.Activities;
using Carbon.Contracts.Adventures.Fishing;
using Carbon.Economy.Fishing;
using Carbon.Primitives.Random;
using Carbon.Simulation.Fishing;

namespace Carbon.Application.World.Fishing;

/// <summary>
/// A strike in time (ADR-208 D1, ADR-209): the species and its weight are rolled, stay here, and their contest begins.
/// Rubbish does not fight: it is landed at once.
/// </summary>
internal sealed class FishingStrike(
    BitingFish biting, FishingRolls rolls, WorldTables tables, FishingLines lines, LineNews news, FishLanding landing, IWorldClock clock)
{
    public void StrikeLocked(PlayerState state)
    {
        Hooked hooked = biting.RollLocked(state);
        if (hooked.Rubbish != 0U)
        {
            landing.LandRubbishLocked(state, hooked.Rubbish);
            return;
        }

        if (hooked.Fish.ItemId == 0U)
        {
            lines.EndLocked(state, FishingPhase.Cancelled);
            return;
        }

        FishingTable table = tables.Fishing!;
        ref FishingLine line = ref state.Fishing;
        _ = table.TryGetRod(line.RodItemId, out FishingRod rod);
        _ = table.TryGetBait(line.BaitId, out FishingBait bait);
        rod = rod with { ZoneSize = rod.ZoneSize + bait.ZoneBonus };
        FishSpec fish = hooked.Fish;
        DeterministicRandom random = rolls.NextLocked(rolls.Key, state.Session.PlayerNetworkId);
        FishFightSetup setup = FishFightPath.Draw(table, in rod, in fish, ref random);

        line.Phase = FishingPhase.Fighting;
        line.Fight = new FishFight(setup, fish.ItemId, (uint)hooked.Grams, hooked.Size, clock.CurrentTick);
        news.StruckLocked(state, in line);
    }
}
