// Copyright (c) 2026 PPN Systems. All rights reserved.


namespace Carbon.BalanceSim;

/// <summary>One fifth floor of the tower.</summary>
/// <param name="Floor">The floor.</param>
/// <param name="Level">Monster level there.</param>
/// <param name="Gold">Gold of every floor up to it.</param>
/// <param name="ItemValue">Mean vendor value of every chest up to it.</param>
/// <param name="ClimbSeconds">Fighting and resting from floor 1 to it, by the hero of its level.</param>
/// <param name="HuntingValue">Kill gold of that time at the same level.</param>
/// <param name="BossFloorSeconds">Time to clear the boss floor.</param>
/// <param name="LimitSeconds">Floor time limit.</param>
/// <param name="HasOwnHero">Whether the run reached the stage of the level, so a hero of it was measured.</param>
internal sealed record TowerRow(int Floor, int Level, long Gold, long ItemValue, double ClimbSeconds, double HuntingValue, double BossFloorSeconds, int LimitSeconds, bool HasOwnHero)
{
    /// <summary>Gets what all rewards up to the floor are worth.</summary>
    public long Total => this.Gold + this.ItemValue;

    /// <summary>Gets that worth as a share of the hunting value.</summary>
    public double Share => this.HuntingValue <= 0d ? 0d : this.Total / this.HuntingValue;
}
