// Copyright (c) 2026 PPN Systems. All rights reserved.

namespace Carbon.BalanceSim;

/// <summary>What an hour of hunting at one level gives.</summary>
/// <param name="Kills">Monsters killed.</param>
/// <param name="Power">Combat Power earned.</param>
/// <param name="Gold">Gold looted and the items at the best price a trader pays.</param>
internal readonly record struct HuntingHour(double Kills, double Power, double Gold);

/// <summary>An hour in the underworld against an hour on the surface for the run's hero of a level.</summary>
/// <param name="Level">Level of the hero and of the monsters.</param>
/// <param name="Above">The surface's hour.</param>
/// <param name="Below">The underworld's hour.</param>
/// <param name="Alone">The underworld's hour of one who is alone, so that the gloam stalker comes (ADR-231).</param>
internal sealed record UnderworldRow(int Level, HuntingHour Above, HuntingHour Below, HuntingHour Alone)
{
    /// <summary>Gets what the lone hour below, with the stalker in it, is worth in hours above.</summary>
    public double LoneWorth => ((this.Alone.Power / this.Above.Power) + (this.Alone.Gold / this.Above.Gold)) * 0.5d;

    /// <summary>Gets the Power below as a share of the Power above.</summary>
    public double PowerShare => this.Below.Power / this.Above.Power;

    /// <summary>Gets the gold below as a share of the gold above.</summary>
    public double GoldShare => this.Below.Gold / this.Above.Gold;

    /// <summary>Gets what the hour below is worth in hours above: the mean of the two shares.</summary>
    public double Worth => (this.PowerShare + this.GoldShare) * 0.5d;
}
