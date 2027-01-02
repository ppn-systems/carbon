// Copyright (c) 2026 PPN Systems. All rights reserved.

namespace Carbon.BalanceSim;

/// <summary>What the great rocks of one band of strength are worth (ADR-228 D3).</summary>
/// <param name="MinTier">The lowest zone tier of the band.</param>
/// <param name="TableWorth">Mean sale value of what one rock holds besides its stone.</param>
/// <param name="TwoOreRolls">Mean sale value of two ore veins of the band, in the kind of mine where that is least.</param>
/// <param name="RocksPerHour">Great rocks broken in an hour of mining.</param>
/// <param name="GemsPerHour">Rough gems those rocks give.</param>
internal sealed record GreatRockRow(int MinTier, double TableWorth, double TwoOreRolls, double RocksPerHour, double GemsPerHour);
