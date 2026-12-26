// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Collections.Generic;
using System.Linq;
using Carbon.Economy;

namespace Carbon.BalanceSim;

/// <summary>
/// The ore and foliage the character gathers, at the profile's gathering rate: the gathering time goes to what is missing,
/// the scarcest first, and what time is left to every vein worth working.
/// </summary>
internal sealed class Gathering(BalanceProfile profile, GameEconomy economy, GearLadder ladder, CharacterState state, VeinField field)
{
    private readonly double[] _veinCarry = new double[field.Veins.Count];

    // A vein that gives less an hour is scarcer.
    private readonly int[] _scarcestFirst = [.. Enumerable.Range(0, field.Veins.Count).OrderBy(v => field.Veins[v].PerHour).ThenByDescending(v => field.Veins[v].MinLevel)];

    /// <summary>Spends a minute at one vein instead of a fight.</summary>
    /// <param name="vein">Index of the vein.</param>
    public void MineForAMinute(int vein)
    {
        const double MinuteSeconds = 60d;
        this.Yield(vein, field.Veins[vein].PerHour / 60d);
        state.SpendMining(MinuteSeconds);
    }

    /// <summary>Gathers in the gathering share of an interval.</summary>
    /// <param name="level">Current level.</param>
    /// <param name="lowestWornTier">Lowest gear tier worn: veins of earlier tiers are left once enough is held.</param>
    /// <param name="hours">Length of the interval.</param>
    /// <param name="missing">Units still lacking of each vein's ore.</param>
    public void Gather(int level, int lowestWornTier, double hours, IReadOnlyList<double> missing)
    {
        double left = profile.GatherShare * hours;
        foreach (int vein in _scarcestFirst)
        {
            if (missing[vein] <= 0d || field.Veins[vein].MinLevel > level + FarmPlan.ReachStages || left <= 0d)
            {
                continue;
            }

            double spent = Math.Min(left, missing[vein] / field.Veins[vein].PerHour);
            this.Yield(vein, field.Veins[vein].PerHour * spent);
            left -= spent;
        }

        if (left > 0d)
        {
            this.Spread(level, lowestWornTier, left);
        }
    }

    private void Spread(int level, int lowestWornTier, double hours)
    {
        int minTierStage = ladder.RequiredLevel[Math.Clamp(lowestWornTier, 1, ladder.TierCount)];
        int[] worth = [.. Enumerable.Range(0, field.Veins.Count).Where(v => this.IsWorthGathering(v, level, minTierStage))];
        foreach (int vein in worth)
        {
            this.Yield(vein, field.Veins[vein].PerHour * hours / worth.Length);
        }
    }

    // The first two veins stay worth it for the whole run.
    private bool IsWorthGathering(int index, int level, int minTierStage)
    {
        Vein vein = field.Veins[index];
        return vein.MinLevel <= level + FarmPlan.ReachStages &&
            (index < 2 || vein.MinLevel >= minTierStage || state.Stock.Count(economy.Items.ResolveId(vein.Ore)) < Purse.KeepPerMaterial);
    }

    private void Yield(int vein, double units)
    {
        _veinCarry[vein] += units;
        long whole = (long)Math.Floor(_veinCarry[vein] + 1e-9);
        _veinCarry[vein] -= whole;
        state.Stock.Obtain(economy.Items.ResolveId(field.Veins[vein].Ore), whole);
    }
}
