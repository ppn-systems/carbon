// Copyright (c) 2026 PPN Systems. All rights reserved.

using Carbon.Contracts.Adventures.Rifts;

namespace Carbon.BalanceSim;

/// <summary>One rift tier, fought by so many members.</summary>
/// <param name="Tier">Tier.</param>
/// <param name="Members">Members who fight.</param>
/// <param name="Level">Monster level.</param>
/// <param name="Gold">Reward without the clock bonus.</param>
/// <param name="HuntingValue">Kill gold of 20 minutes of hunting at the level.</param>
/// <param name="First">First rule of the slowest pair.</param>
/// <param name="Second">Second rule of the slowest pair.</param>
/// <param name="FightSeconds">Longest fighting time of any pair.</param>
/// <param name="WorstSeconds">Clock under that pair with the estimated deaths charged.</param>
/// <param name="LimitSeconds">The run's clock.</param>
internal sealed record RiftRow(int Tier, int Members, int Level, long Gold, double HuntingValue, RiftModifier First, RiftModifier Second, double FightSeconds, double WorstSeconds, int LimitSeconds)
{
    /// <summary>Gets what the shards of one paid run sell for.</summary>
    public double ShardValue { get; init; }

    /// <summary>Gets the reward as a share of the hunting value.</summary>
    public double Share => this.HuntingValue <= 0d ? 0d : this.Gold / this.HuntingValue;
}
