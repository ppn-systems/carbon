// Copyright (c) 2026 PPN Systems. All rights reserved.

namespace Carbon.Economy.Fishing;

/// <summary>A validated rod of <see cref="FishingTable"/>.</summary>
/// <param name="ItemId">Rod item id.</param>
/// <param name="Rank">Position in the rod list, worst first; a better rod lands everything a worse one does.</param>
/// <param name="MinWaitSeconds">Shortest wait for a bite.</param>
/// <param name="MaxWaitSeconds">Longest wait for a bite.</param>
/// <param name="ZoneSize">Height of the zone in a contest, in track units.</param>
/// <param name="Sizes">How often it hooks each size of fish.</param>
/// <param name="RubbishScale">What the chance of rubbish is multiplied by.</param>
public readonly record struct FishingRod(
    uint ItemId, int Rank, float MinWaitSeconds, float MaxWaitSeconds, int ZoneSize, FishSizeShares Sizes, float RubbishScale);
