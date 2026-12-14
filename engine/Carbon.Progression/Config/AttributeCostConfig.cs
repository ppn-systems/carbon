// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;

namespace Carbon.Progression.Config;

/// <summary>
/// Escalating Potential (TN) cost curve for direct attribute upgrades (ADR-080).
/// Step <c>k</c> (0-based) costs <c>BaseCost + (LinearCost * k) + (QuadraticCost * k * k)</c>.
/// </summary>
public sealed class AttributeCostConfig
{
    /// <summary>Gets the base Potential cost for step 0.</summary>
    public ulong BaseCost { get; init; } = 100UL;

    /// <summary>Gets the linear Potential cost increment per existing step.</summary>
    public ulong LinearCost { get; init; } = 35UL;

    /// <summary>Gets the quadratic Potential cost increment per existing step squared.</summary>
    public ulong QuadraticCost { get; init; } = 2UL;

    /// <summary>Computes the Potential cost of a single step at current step <paramref name="currentSteps"/>.</summary>
    public ulong ComputeStepCost(uint currentSteps)
    {
        UInt128 k = currentSteps;
        UInt128 cost = this.BaseCost + (this.LinearCost * k) + (this.QuadraticCost * k * k);
        return cost >= ulong.MaxValue ? ulong.MaxValue : (ulong)cost;
    }

    /// <summary>
    /// Computes the total Potential cost of purchasing <paramref name="count"/> consecutive steps starting from
    /// <paramref name="currentSteps"/>, using 128-bit arithmetic to prevent overflow.
    /// </summary>
    public ulong ComputeBatchCost(uint currentSteps, uint count)
    {
        if (count == 0U)
        {
            return 0UL;
        }

        // Closed-form sum for sum_{i=0..n-1} (base + linear*(k+i) + quad*(k+i)^2)
        // = n * base + linear * (n*k + n*(n-1)/2) + quad * (n*k^2 + k*n*(n-1) + (n-1)*n*(2n-1)/6)
        UInt128 n = count;
        UInt128 k = currentSteps;
        UInt128 sumI = n * (n - 1) / 2;
        UInt128 sumISq = (n - 1) * n * ((2 * n) - 1) / 6;

        UInt128 total =
            (n * this.BaseCost) +
            (this.LinearCost * ((n * k) + sumI)) +
            (this.QuadraticCost * ((n * k * k) + (2 * k * sumI) + sumISq));

        return total >= ulong.MaxValue ? ulong.MaxValue : (ulong)total;
    }
}
