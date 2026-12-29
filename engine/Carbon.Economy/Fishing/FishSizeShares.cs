// Copyright (c) 2026 PPN Systems. All rights reserved.

using Carbon.Contracts.Adventures.Fishing;
using Carbon.Simulation.Fishing;

namespace Carbon.Economy.Fishing;

/// <summary>How often each size of fish comes up, as amounts of any scale.</summary>
/// <param name="Small">Small fish.</param>
/// <param name="Common">Common fish.</param>
/// <param name="Large">Large fish.</param>
/// <param name="Giant">Giants.</param>
public readonly record struct FishSizeShares(float Small, float Common, float Large, float Giant)
{
    /// <summary>Gets the four together.</summary>
    public float Total => this.Small + this.Common + this.Large + this.Giant;

    /// <summary>Gets these shares as <paramref name="bait"/> changes them.</summary>
    public FishSizeShares With(in FishingBait bait) => new(
        this.Small * bait.SmallBoost, this.Common * bait.CommonBoost, this.Large * bait.LargeBoost, this.Giant * bait.GiantBoost);

    /// <summary>Gets the size a number drawn uniformly from 0 up to 1 falls on.</summary>
    public FishSize Draw(float unit)
    {
        float at = unit * this.Total;
        return at < this.Small ? FishSize.Small
            : at < this.Small + this.Common ? FishSize.Common
            : at < this.Small + this.Common + this.Large ? FishSize.Large
            : FishSize.Giant;
    }

    /// <summary>
    /// Gets the pieces a catch gives on average, over contests all of the same kind: <paramref name="perfect"/> ones
    /// raise every size by one.
    /// </summary>
    public double MeanPieces(bool perfect) =>
        ((this.Small * FishSizes.Pieces(FishSizes.Raised(FishSize.Small, perfect))) +
         (this.Common * FishSizes.Pieces(FishSizes.Raised(FishSize.Common, perfect))) +
         (this.Large * FishSizes.Pieces(FishSizes.Raised(FishSize.Large, perfect))) +
         (this.Giant * FishSizes.Pieces(FishSizes.Raised(FishSize.Giant, perfect)))) / (double)this.Total;
}
