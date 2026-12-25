// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using Carbon.Economy;

namespace Carbon.BalanceSim;

/// <summary>The ore and foliage the character gathers, at the profile's gathering rate.</summary>
internal sealed class Gathering(BalanceProfile profile, GameEconomy economy, GearLadder ladder, CharacterState state)
{
    private readonly double[] _veinCarry = new double[profile.Veins.Count];

    /// <summary>Spends a minute at one vein instead of a fight.</summary>
    /// <param name="vein">Index of the vein in the profile.</param>
    public void MineForAMinute(int vein)
    {
        const double MinuteSeconds = 60d;
        this.Yield(vein, profile.Veins[vein].PerGatherHour / 60d);
        state.Seconds += MinuteSeconds;
    }

    /// <summary>Gathers the surface foliage and zone veins of the gathering share of an interval.</summary>
    /// <param name="level">Current level.</param>
    /// <param name="lowestWornTier">Lowest gear tier worn: veins of earlier tiers are left once enough is held.</param>
    /// <param name="hours">Length of the interval.</param>
    public void Gather(int level, int lowestWornTier, double hours)
    {
        int minTierStage = ladder.RequiredLevel[Math.Clamp(lowestWornTier, 1, ladder.TierCount)];
        int eligibleVeins = 0;
        for (int v = 0; v < profile.Veins.Count; v++)
        {
            if (this.IsWorthGathering(v, level, minTierStage))
            {
                eligibleVeins++;
            }
        }

        if (eligibleVeins == 0)
        {
            return;
        }

        double sharePerVein = profile.GatherShare / eligibleVeins;
        for (int v = 0; v < profile.Veins.Count; v++)
        {
            if (this.IsWorthGathering(v, level, minTierStage))
            {
                this.Yield(v, profile.Veins[v].PerGatherHour * sharePerVein * hours);
            }
        }
    }

    // The first two veins stay worth it for the whole run.
    private bool IsWorthGathering(int index, int level, int minTierStage)
    {
        VeinRate vein = profile.Veins[index];
        return vein.MinLevel <= level + FarmPlan.ReachStages &&
            (index < 2 || vein.MinLevel >= minTierStage || state.Stock.Count(economy.Items.ResolveId(vein.Ore)) < Purse.KeepPerMaterial);
    }

    private void Yield(int vein, double units)
    {
        _veinCarry[vein] += units;
        long whole = (long)Math.Floor(_veinCarry[vein]);
        _veinCarry[vein] -= whole;
        state.Stock.Obtain(economy.Items.ResolveId(profile.Veins[vein].Ore), whole);
    }
}
