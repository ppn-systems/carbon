// Copyright (c) 2026 PPN Systems. All rights reserved.

using System.Collections.Generic;

namespace Carbon.BalanceSim;

/// <summary>The hours at the ore veins for the ore of one kit of each tier, from empty hands.</summary>
internal sealed class KitOre(GearLadder ladder, OreDemand demand, VeinField field)
{
    /// <summary>Gets the hours of one tier.</summary>
    /// <param name="tier">Tier.</param>
    /// <returns>Hours at the ore veins.</returns>
    public double Hours(int tier)
    {
        double[] units = demand.Empty();
        Dictionary<uint, long> left = [];
        for (int s = 0; s < GearLadder.Slots.Length; s++)
        {
            if (ladder.Kit(tier, s) is { } piece)
            {
                demand.Add(piece.Id, 1L, static _ => 0L, left, units);
            }
        }

        double hours = 0d;
        for (int v = 0; v < units.Length; v++)
        {
            if (field.Veins[v].IsMineral)
            {
                hours += units[v] / field.Veins[v].PerHour;
            }
        }

        return hours;
    }
}
