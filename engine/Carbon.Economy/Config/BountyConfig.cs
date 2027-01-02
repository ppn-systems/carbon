// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Collections.Generic;
using Carbon.Contracts.Adventures.Bounties;

namespace Carbon.Economy.Config;

/// <summary>Daily bounty tunables (<c>economy.json → bounty</c>). Server-only.</summary>
public sealed record BountyConfig
{
    /// <summary>Gets the most gold a claim pays for each stage of the claimer.</summary>
    public long GoldPerStage { get; set; } = 10;

    /// <summary>
    /// Gets the factor of each rank on the gold cap, from Wood to Mythic (ADR-224 D1): each above zero and above the one
    /// before it. The balance simulation lowers a rank that would earn more than its limit over hunting.
    /// </summary>
    public IReadOnlyList<double> GoldRankFactors { get; set; } = [0.95d, 1d, 1.02d, 1.03d, 1.2d, 1.5d, 4d, 6d];

    /// <summary>Gets the most gold a claim of the rank in <paramref name="slot"/> pays a character of <paramref name="stage"/>.</summary>
    public long GetGoldCap(int stage, int slot) =>
        (long)Math.Round(this.GoldPerStage * Math.Max(1, stage) * this.GoldRankFactors[slot], MidpointRounding.AwayFromZero);

    /// <summary>Whether there is one factor a rank, rising from above zero.</summary>
    internal bool AreRankFactorsValid()
    {
        if (this.GoldRankFactors.Count != BountyTierCatalog.TierCount || this.GoldRankFactors[0] is not > 0d)
        {
            return false;
        }

        for (int i = 1; i < this.GoldRankFactors.Count; i++)
        {
            if (!(this.GoldRankFactors[i] > this.GoldRankFactors[i - 1] && this.GoldRankFactors[i] <= 100d))
            {
                return false;
            }
        }

        return true;
    }
}
