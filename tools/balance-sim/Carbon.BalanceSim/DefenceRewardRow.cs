// Copyright (c) 2026 PPN Systems. All rights reserved.


namespace Carbon.BalanceSim;

/// <summary>A won battle against 20 minutes of hunting over one stage band.</summary>
/// <param name="MinLevel">First stage.</param>
/// <param name="MaxLevel">Last stage.</param>
/// <param name="RewardGold">Expected gold of the reward.</param>
/// <param name="RewardMaterials">Expected sale value of its materials.</param>
/// <param name="Hunting">Gold looted and sales of 20 minutes of the run in this band.</param>
internal sealed record DefenceRewardRow(int MinLevel, int MaxLevel, double RewardGold, double RewardMaterials, double Hunting)
{
    /// <summary>Gets the reward as a share of the hunting it stands for.</summary>
    public double Ratio => this.Hunting <= 0d ? 0d : (this.RewardGold + this.RewardMaterials) / this.Hunting;
}
