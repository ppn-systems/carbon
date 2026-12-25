// Copyright (c) 2026 PPN Systems. All rights reserved.


namespace Carbon.BalanceSim;

/// <summary>One measured stage.</summary>
/// <param name="Stage">Player stage.</param>
/// <param name="Gold">Mean gold of a share.</param>
/// <param name="ItemValue">Mean vendor value of its materials.</param>
/// <param name="Hunting">Kill gold of 15 minutes there.</param>
internal sealed record WorldBossRow(int Stage, double Gold, double ItemValue, double Hunting)
{
    /// <summary>Gets the share over the hunting value.</summary>
    public double Ratio => this.Hunting <= 0d ? 0d : (this.Gold + this.ItemValue) / this.Hunting;
}
