// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Collections.Generic;

namespace Carbon.BalanceSim;

/// <summary>
/// The ore the next kit and the next forge step still lack: every missing piece and material is followed down its recipes,
/// what is held is taken off on the way, and what a vein gives is counted.
/// </summary>
internal sealed class OreShortage(GearLadder ladder, CharacterState state, Wardrobe wardrobe, Forging forging, OreDemand demand)
{
    /// <summary>Gets the units lacking of each vein's ore.</summary>
    /// <returns>One entry per vein, in the order of the field.</returns>
    public double[] ByVein()
    {
        double[] missing = demand.Empty();
        Dictionary<uint, long> held = [];
        int kit = Math.Min(ladder.TierCount, wardrobe.LowestBest + 1);
        for (int s = 0; s < GearLadder.Slots.Length; s++)
        {
            if (wardrobe.TierOf(s) < kit && ladder.Kit(kit, s) is { } piece)
            {
                demand.Add(piece.Id, 1L, state.Stock.Count, held, missing);
            }
        }

        foreach ((uint itemId, long quantity) in forging.NextStepMaterials())
        {
            demand.Add(itemId, quantity, state.Stock.Count, held, missing);
        }

        return missing;
    }
}
