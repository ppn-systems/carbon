// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Globalization;
using System.IO;
using System.Linq;
using Carbon.Economy.Fishing;
using Carbon.Economy.Trading;
using Carbon.Economy.Vendor;
using Carbon.Maps.Biomes;
using Carbon.Maps.Hydrology;
using Carbon.Primitives.Random;
using FluentAssertions;
using Xunit;
using Xunit.Abstractions;

namespace Carbon.Economy.Tests;

/// <summary>The server-only fishing table (ADR-083): what it rejects, what bites where, and what fishing earns.</summary>
public sealed class FishingTableTests(ITestOutputHelper output)
{
    private static readonly string s_json = ShippedConfig.Read("fishing.json");

    [Theory]
    [InlineData("\"item\": \"minnow\"", "\"item\": \"no_such_fish\"", "unknown item")]
    [InlineData("\"item\": \"wood_rod\"", "\"item\": \"wood_axe\"", "Fishing capability")]
    [InlineData("\"castRangeTiles\": 6", "\"castRangeTiles\": 40", "castRangeTiles")]
    [InlineData("\"reelWindowSeconds\": 1.5", "\"reelWindowSeconds\": 0.1", "reelWindowSeconds")]
    [InlineData("\"minWaitSeconds\": 6, \"maxWaitSeconds\": 12", "\"minWaitSeconds\": 13, \"maxWaitSeconds\": 12", "minWaitSeconds")]
    [InlineData("\"weight\": 75", "\"weight\": 0", "weight")]
    [InlineData("\"fromHour\": 6, \"toHour\": 18", "\"fromHour\": 6, \"toHour\": 30", "toHour")]
    [InlineData("\"minRod\": \"wood_rod\"", "\"minRod\": \"gold_rod\"", "unknown rod")]
    [InlineData("[\"Deep\", \"Abyss\"]", "[]", "no water tier")]
    [InlineData("[\"Deep\", \"Abyss\"]", "[\"Dry\"]", "unknown water tier")]
    public void LoadFromJson_BrokenDocument_IsRejected(string find, string replace, string problem)
    {
        ArgumentNullException.ThrowIfNull(find);
        s_json.Should().Contain(find, "the case must change the shipped document");
        int at = s_json.IndexOf(find, StringComparison.Ordinal);
        string broken = string.Concat(s_json.AsSpan(0, at), replace, s_json.AsSpan(at + find.Length));

        Action load = () => FishingTable.LoadFromJson(broken, ShippedConfig.Items);

        load.Should().Throw<InvalidDataException>().WithMessage($"*{problem}*");
    }

    [Fact]
    public void LoadFromJson_TierWithNoFishAtSomeHour_IsRejected()
    {
        // The one all-day fish of every tier now stops at night.
        string broken = s_json.Replace("\"fromHour\": 0, \"toHour\": 24, \"minRod\": \"wood_rod\"", "\"fromHour\": 6, \"toHour\": 18, \"minRod\": \"wood_rod\"", StringComparison.Ordinal);

        Action load = () => FishingTable.LoadFromJson(broken, ShippedConfig.Items);

        load.Should().Throw<InvalidDataException>().WithMessage("*no fish bites*");
    }

    [Fact]
    public void RollFish_BetterRod_OpensFishTheWorstRodNeverLands()
    {
        FishingTable table = ShippedConfig.Fishing;
        uint[] worst = Landed(table, rank: 0);
        uint[] best = Landed(table, rank: table.Rods.Length - 1);

        best.Should().Contain(worst).And.HaveCountGreaterThan(worst.Length);
        best.Should().HaveCount(table.Fish.Length, "every fish can be caught");
        for (int i = 1; i < table.Rods.Length; i++)
        {
            table.Rods[i].MinWaitSeconds.Should().BeLessThan(table.Rods[i - 1].MinWaitSeconds);
            table.Rods[i].MaxWaitSeconds.Should().BeLessThan(table.Rods[i - 1].MaxWaitSeconds);
        }
    }

    [Fact]
    public void Gold_FromSellingFish_IsAtMostHalfOfHuntingAtEveryLevelWithEveryRod()
    {
        // ADR-083 D6. Items have no level lock (ADR-080), so every rod is judged against every band of the report.
        (string Band, double PerHour)[] hunting = [.. File.ReadAllLines(Path.Combine(AppContext.BaseDirectory, "config", "gold-bands.csv"))
            .Skip(1)
            .Where(line => line.Length > 0)
            .Select(line => line.Split(','))
            .Select(c => ($"{c[0]}-{c[1]}", double.Parse(c[3], CultureInfo.InvariantCulture) / double.Parse(c[2], CultureInfo.InvariantCulture)))];
        hunting.Should().NotBeEmpty();
        FishingTable table = ShippedConfig.Fishing;

        foreach (FishingRod rod in table.Rods)
        {
            double best = BestGoldPerHour(table, rod);
            output.WriteLine($"rod {rod.ItemId}: at most {best:F0} gold/h; hunting {string.Join(", ", hunting.Select(h => $"{h.Band}: {h.PerHour:F0}"))}");
            foreach ((string band, double perHour) in hunting)
            {
                best.Should().BeLessThanOrEqualTo(perHour / 2, $"rod {rod.ItemId} in its best water must stay under half of band {band}");
            }
        }
    }

    // The richest water, hour and biome for this rod, sold to whichever buyer pays most, reeling the moment it bites.
    private static double BestGoldPerHour(FishingTable table, FishingRod rod)
    {
        PriceBook prices = new(ShippedConfig.Items, ShippedConfig.Economy);
        GameEconomy economy = GameEconomy.LoadFromDirectory(Path.Combine(AppContext.BaseDirectory, "config"));
        double best = 0;
        for (WaterDepthTier tier = WaterDepthTier.Shore; tier <= WaterDepthTier.Abyss; tier++)
        {
            for (int hour = 0; hour < 24; hour++)
            {
                foreach (BiomeKind biome in Enum.GetValues<BiomeKind>())
                {
                    double weight = 0;
                    double value = 0;
                    foreach (FishSpec fish in table.Fish)
                    {
                        if (fish.Bites(tier, hour, biome, rod.Rank))
                        {
                            long price = prices.GetSellPrice(fish.ItemId);
                            foreach (TraderProfile trader in economy.Traders!.Profiles)
                            {
                                price = Math.Max(price, prices.GetSellPrice(fish.ItemId, trader));
                            }

                            weight += fish.Weight;
                            value += fish.Weight * price;
                        }
                    }

                    best = Math.Max(best, value / weight);
                }
            }
        }

        return best * 3600.0 / ((rod.MinWaitSeconds + rod.MaxWaitSeconds) / 2.0);
    }

    private static uint[] Landed(FishingTable table, int rank)
    {
        DeterministicRandom random = new(1UL);
        return [.. Enumerable.Range(0, 200_000)
            .Select(i => table.RollFish((WaterDepthTier)(1 + (i % 5)), i / 5 % 24, BiomeKind.LushPlains, rank, ref random))
            .Distinct()
            .Order()];
    }
}
