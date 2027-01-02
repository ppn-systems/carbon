// Copyright (c) 2026 PPN Systems. All rights reserved.

using System.Collections.Generic;
using System.Collections.Immutable;
using System.IO;
using Carbon.Items.Definitions;

namespace Carbon.Economy.Treasure;

/// <summary>The checked great rocks of <c>treasure.json</c> (ADR-228 D3): each band's weights are its percentages.</summary>
public sealed class GreatRockTable
{
    // Starfall ore never comes out of a rock (ADR-228 D3).
    private const string StarfallCode = "starfall_ore";

    private const int WholeBand = 100;

    private readonly ImmutableArray<GreatRockBand> _bands;

    private GreatRockTable(ImmutableArray<GreatRockBand> bands, float warningSeconds)
    {
        _bands = bands;
        this.WarningSeconds = warningSeconds;
    }

    /// <summary>Gets the bands, weakest first.</summary>
    public ImmutableArray<GreatRockBand> Bands => _bands;

    /// <summary>Gets the pause before a monster comes out of a rock, in seconds.</summary>
    public float WarningSeconds { get; }

    /// <summary>Gets the strongest band a place of this tier has reached, if the table has bands.</summary>
    public bool TryGetBand(int tier, out GreatRockBand band)
    {
        for (int i = _bands.Length - 1; i >= 0; i--)
        {
            if (i == 0 || tier >= _bands[i].MinTier)
            {
                band = _bands[i];
                return true;
            }
        }

        band = null!;
        return false;
    }

    internal static GreatRockTable Compile(GreatRockEntry? entry, ItemCatalog items)
    {
        Require(entry is { WarningSeconds: >= 0f and <= 5f }, "greatRocks needs warningSeconds 0..5");
        IReadOnlyList<GreatRockBandEntry> bands = entry!.Bands ?? [];
        Require(bands.Count is >= 1 and <= 8, "greatRocks holds 1..8 bands");
        ImmutableArray<GreatRockBand>.Builder built = ImmutableArray.CreateBuilder<GreatRockBand>(bands.Count);
        for (int i = 0; i < bands.Count; i++)
        {
            GreatRockBandEntry band = bands[i];
            Require(i == 0 ? band.MinTier == 0 : band.MinTier > bands[i - 1].MinTier, "greatRocks bands must start at tier 0 and rise");
            Require(band.Contents is { Count: > 0 and <= 16 }, "a great rock band holds 1..16 contents");
            ImmutableArray<GreatRockContent>.Builder contents = ImmutableArray.CreateBuilder<GreatRockContent>(band.Contents.Count);
            foreach (GreatRockContentEntry content in band.Contents)
            {
                Require(content.Weight is > 0 and <= 100_000, "a great rock content needs a weight");
                contents.Add(Judge(content, items));
            }

            int total = 0;
            foreach (GreatRockContent content in contents)
            {
                total += content.Weight;
            }

            Require(total == WholeBand, $"the great rock band from tier {band.MinTier} shares out {total}, not {WholeBand}");
            Require(band.Fallback is { Item.Length: > 0, Monster: false }, "a great rock band needs an item as its fallback");
            built.Add(new GreatRockBand(band.MinTier, contents.MoveToImmutable(), Judge(band.Fallback!, items)));
        }

        return new GreatRockTable(built.MoveToImmutable(), entry.WarningSeconds);
    }

    private static GreatRockContent Judge(GreatRockContentEntry content, ItemCatalog items)
    {
        if (string.IsNullOrEmpty(content.Item))
        {
            Require(content.Quantity == 0, "a great rock content without an item has no quantity");
            return new GreatRockContent(content.Weight, 0U, 0, content.Monster);
        }

        Require(!content.Monster, $"a great rock content is '{content.Item}' or a monster, not both");
        Require(content.Item != StarfallCode, "a great rock never holds starfall ore");
        Require(items.TryGetByCode(content.Item, out ItemCatalogEntry? item), $"greatRocks names unknown item '{content.Item}'");
        Require(content.Quantity >= 1 && content.Quantity <= item!.MaxStack, $"great rock content '{content.Item}' has a bad quantity");
        return new GreatRockContent(content.Weight, item!.Id, content.Quantity, IsMonster: false);
    }

    private static void Require(bool condition, string problem)
    {
        if (!condition)
        {
            throw new InvalidDataException($"{TreasureTable.FileName}: {problem}.");
        }
    }
}
