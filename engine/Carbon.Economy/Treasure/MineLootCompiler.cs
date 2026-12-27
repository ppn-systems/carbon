// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Collections.Generic;
using System.Collections.Immutable;
using System.IO;
using Carbon.Items.Catalog;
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
            built.Add(new MineLootBand(band.MinTier, band.MinTiles, Pool(band.Crypt, items), Pool(band.Cache, items)));
        }

        return new MineLootBands(built.MoveToImmutable());
    }

    private static MineLootPool Pool(IReadOnlyList<TreasureLootEntry>? entries, ItemCatalog items)
    {
        Require(entries is { Count: > 0 }, "a mine chest needs things to hold");
        ImmutableArray<MineLootEntry>.Builder pool = ImmutableArray.CreateBuilder<MineLootEntry>(entries!.Count);
        foreach (TreasureLootEntry entry in entries)
        {
            Require(items.TryGetByCode(entry.Item ?? string.Empty, out ItemCatalogEntry? item) && item.Id is > 0U and <= ushort.MaxValue,
                $"mine chest names unknown item '{entry.Item}'");
            Require(entry.Weight is > 0 and <= 100_000 && entry.Min >= 1 && entry.Max >= entry.Min && entry.Max <= Math.Max(1, item!.MaxStack),
                $"mine chest entry '{entry.Item}' is invalid");
            pool.Add(new MineLootEntry(item!, entry.Weight, entry.Min, entry.Max));
        }

        return new MineLootPool(pool.MoveToImmutable());
    }

    private static void Require(bool condition, string problem)
    {
        if (!condition)
        {
            throw new InvalidDataException($"{TreasureTable.FileName}: {problem}.");
        }
    }
}
