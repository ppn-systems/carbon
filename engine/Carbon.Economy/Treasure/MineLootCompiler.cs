// Copyright (c) 2026 PPN Systems. All rights reserved.

using System.Collections.Generic;
using System.Collections.Immutable;
using System.IO;
using Carbon.Economy.Chests;
using Carbon.Items.Definitions;

namespace Carbon.Economy.Treasure;

/// <summary>Judges the mine chest bands of <c>treasure.json</c> and builds them against the items.</summary>
internal static class MineLootCompiler
{
    public static MineLootBands Compile(IReadOnlyList<MineBandEntry>? bands, ItemCatalog items)
    {
        Require(bands is { Count: > 0 and <= 8 }, "mineBands must hold 1..8 bands");
        ImmutableArray<MineLootBand>.Builder built = ImmutableArray.CreateBuilder<MineLootBand>(bands!.Count);
        for (int i = 0; i < bands.Count; i++)
        {
            MineBandEntry band = bands[i];
            Require(
                i == 0
                    ? band.MinTier == 0 && band.MinTiles == 0
                    : band.MinTier >= bands[i - 1].MinTier && band.MinTiles >= bands[i - 1].MinTiles &&
                      (band.MinTier > bands[i - 1].MinTier || band.MinTiles > bands[i - 1].MinTiles),
                "mineBands must start at tier 0 and grow stronger");
            built.Add(new MineLootBand(
                band.MinTier,
                band.MinTiles,
                ChestLootPool.Compile(band.Crypt, items, TreasureTable.FileName, "mine chest"),
                ChestLootPool.Compile(band.Cache, items, TreasureTable.FileName, "mine chest")));
        }

        return new MineLootBands(built.MoveToImmutable());
    }

    private static void Require(bool condition, string problem)
    {
        if (!condition)
        {
            throw new InvalidDataException($"{TreasureTable.FileName}: {problem}.");
        }
    }
}
