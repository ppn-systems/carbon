// Copyright (c) 2026 PPN Systems. All rights reserved.


namespace Carbon.BalanceSim;

/// <summary>One tower milestone.</summary>
/// <param name="Floor">Milestone floor.</param>
/// <param name="Level">Monster level there.</param>
/// <param name="Gold">Gold of this and every lower milestone.</param>
/// <param name="ItemValue">Vendor value of their items.</param>
/// <param name="HuntingValue">Kill gold of the compared hunting time at the same level.</param>
/// <param name="BossFloorSeconds">Time to kill the boss floor.</param>
/// <param name="LimitSeconds">Floor time limit.</param>
internal sealed record TowerRow(int Floor, int Level, long Gold, long ItemValue, double HuntingValue, double BossFloorSeconds, int LimitSeconds)
{
    /// <summary>Gets the weekly value.</summary>
    public long Total => this.Gold + this.ItemValue;

    /// <summary>Gets the weekly value as a share of the hunting value.</summary>
    public double Share => this.HuntingValue <= 0d ? 0d : this.Total / this.HuntingValue;
}
