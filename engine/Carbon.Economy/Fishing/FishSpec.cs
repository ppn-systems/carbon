// Copyright (c) 2026 PPN Systems. All rights reserved.

using Carbon.Maps.Biomes;
using Carbon.Maps.Hydrology;

namespace Carbon.Economy.Fishing;

/// <summary>A validated fish of <see cref="FishingTable"/>.</summary>
/// <param name="ItemId">Fish item id.</param>
/// <param name="Weight">Roll weight.</param>
/// <param name="TierMask">Bit per <see cref="WaterDepthTier"/>.</param>
/// <param name="FromHour">First hour it bites.</param>
/// <param name="ToHour">Hour it stops; below <paramref name="FromHour"/> the window passes midnight.</param>
/// <param name="BiomeMask">Bit per <see cref="BiomeKind"/>; <c>0</c> means any.</param>
/// <param name="MinRodRank">Worst rod rank that can land it.</param>
/// <param name="Difficulty">1 to 100: how long, fast and close together its moves are in a contest.</param>
/// <param name="Temperament">How it moves in a contest.</param>
/// <param name="MinGrams">Least weight of the species.</param>
/// <param name="MaxGrams">Greatest weight of the species.</param>
/// <param name="IsRare">Whether bait that draws rare fish draws it.</param>
public readonly record struct FishSpec(
    uint ItemId, int Weight, int TierMask, int FromHour, int ToHour, int BiomeMask, int MinRodRank, int Difficulty,
    FishTemperament Temperament, int MinGrams, int MaxGrams, bool IsRare)
{
    /// <summary>Gets whether the fish can bite in this water, at this hour, on this rod.</summary>
    public bool Bites(WaterDepthTier tier, int hour, BiomeKind biome, int rodRank) =>
        rodRank >= this.MinRodRank &&
        (this.TierMask & (1 << (int)tier)) != 0 &&
        (this.BiomeMask == 0 || (this.BiomeMask & (1 << (int)biome)) != 0) &&
        (this.FromHour < this.ToHour ? hour >= this.FromHour && hour < this.ToHour : hour >= this.FromHour || hour < this.ToHour);
}
