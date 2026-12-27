// Copyright (c) 2026 PPN Systems. All rights reserved.

using System.Collections.Immutable;

namespace Carbon.Economy.Treasure;

/// <summary>The chest loot of the mines, weakest band first (ADR-194 D5).</summary>
public sealed class MineLootBands
{
    private readonly ImmutableArray<MineLootBand> _bands;

    internal MineLootBands(ImmutableArray<MineLootBand> bands) => _bands = bands;

    /// <summary>Gets the bands, weakest first.</summary>
    public ImmutableArray<MineLootBand> All => _bands;

    /// <summary>Gets the strongest band a mine of this tier, this far from the origin, has reached.</summary>
    public MineLootBand For(int tier, double tiles)
    {
        for (int i = _bands.Length - 1; i > 0; i--)
        {
            if (tier >= _bands[i].MinTier && tiles >= _bands[i].MinTiles)
            {
                return _bands[i];
            }
        }

        return _bands[0];
    }
}
