// Copyright (c) 2026 PPN Systems. All rights reserved.

namespace Carbon.Items.Repair;

/// <summary>The shares of its maximum at which a durability bar changes its colour (ADR-035).</summary>
/// <param name="LowPercent">The share (percent of max) at or below which the bar turns yellow.</param>
/// <param name="CriticalPercent">The share at or below which it turns red and the owner is warned once.</param>
public readonly record struct DurabilityBands(int LowPercent, int CriticalPercent)
{
    /// <summary>Classifies <paramref name="durability"/> out of <paramref name="maxDurability"/>.</summary>
    /// <param name="durability">Current durability.</param>
    /// <param name="maxDurability">Effective maximum (enhancement included); an item without durability is always healthy.</param>
    /// <returns>The band the durability bar is drawn in.</returns>
    public DurabilityBand Of(float durability, float maxDurability)
    {
        if (maxDurability <= 0f)
        {
            return DurabilityBand.Healthy;
        }

        float percent = durability * 100f / maxDurability;
        return percent <= this.CriticalPercent
            ? DurabilityBand.Critical
            : percent <= this.LowPercent ? DurabilityBand.Low : DurabilityBand.Healthy;
    }
}
