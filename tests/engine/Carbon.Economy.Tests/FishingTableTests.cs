// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Globalization;
using System.IO;
using System.Linq;
using Carbon.Economy.Fishing;
using Carbon.Items.Definitions;
using Carbon.Maps.Biomes;
using Carbon.Maps.Hydrology;
using Carbon.Maps.Weather;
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
        worst.Should().NotBeEmpty();

        best.Should().Contain(worst).And.HaveCountGreaterThan(worst.Length);
        best.Should().HaveCount(table.Fish.Length, "every fish can be caught");
        for (int i = 1; i < table.Rods.Length; i++)
        {
            table.Rods[i].MinWaitSeconds.Should().BeLessThan(table.Rods[i - 1].MinWaitSeconds);
            table.Rods[i].MaxWaitSeconds.Should().BeLessThan(table.Rods[i - 1].MaxWaitSeconds);
        }
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void Gold_FromFishing_RawOrCooked_IsAtMostHalfOfHuntingFromTheStageARodComesBy(bool raining)
    {
        // ADR-083 D6 as amended by ADR-186: fishing is never the best way to earn. A rod is judged from the band where a hero
        // can come by it: a better rod in the first stages is a gift of a friend, and its lead ends with those stages. The fisher may move between waters and hours, keeps what they like to cook,
        // pays the station fee and buys the other ingredients; cooking itself takes no time. Every contest is the shortest
        // there can be (ADR-208 D11) and perfect, and any bait may be on the hook, at its price (ADR-209 D9).
        (int FirstStage, string Band, double PerHour)[] hunting = [.. File.ReadAllLines(Path.Combine(AppContext.BaseDirectory, "config", "gold-bands.csv"))
            .Skip(1)
            .Where(line => line.Length > 0)
            .Select(line => line.Split(','))
            .Select(c => (int.Parse(c[0], CultureInfo.InvariantCulture), $"{c[0]}-{c[1]}", double.Parse(c[3], CultureInfo.InvariantCulture) / double.Parse(c[15], CultureInfo.InvariantCulture)))];
        hunting.Should().NotBeEmpty();
        FishingTable table = ShippedConfig.Fishing;
        FishMarket market = FishMarket.Load(table);

        // ADR-091 D3: rain shortens every wait.
        float wait = raining ? WeatherRules.LoadFromJson(ShippedConfig.Read("weather.json")).RainFishingWaitMultiplier : 1f;
        foreach (FishingRod dry in table.Rods)
        {
            FishingRod rod = dry with { MinWaitSeconds = dry.MinWaitSeconds * wait, MaxWaitSeconds = dry.MaxWaitSeconds * wait };
            FishMarket.Water[] waters = market.CatchesPerHour(table, rod, table.ShortestFightSeconds, perfect: true, withBait: true);
            double raw = waters.Max(market.RawValue);
            double best = market.BestGoldPerHour(waters);
            output.WriteLine($"rod {rod.ItemId}: raw {raw:F0} gold/h, raw or cooked {best:F0} gold/h; hunting {string.Join(", ", hunting.Select(h => $"{h.Band}: {h.PerHour:F0}"))}");
            best.Should().BeGreaterThanOrEqualTo(raw - 1e-6);
            best.Should().BeLessThanOrEqualTo(raw + 1e-6, "cooking earns no more than selling raw: dishes are for eating");
            ShippedConfig.Items.TryGet(dry.ItemId, out ItemCatalogEntry? item).Should().BeTrue();
            int from = item!.RequiredLevel;
            foreach ((_, string band, double perHour) in hunting.Where(h => h.FirstStage >= from))
            {
                best.Should().BeLessThanOrEqualTo(perHour / 2, $"rod {rod.ItemId}, selling raw and cooked, must stay under half of band {band}");
            }
        }
    }

    [Fact]
    public void Gold_FromFishing_TypicalContests_ReachesAtLeastEighteenPercentOfHuntingDry()
    {
        (int FirstStage, string Band, double PerHour)[] hunting = [.. File.ReadAllLines(Path.Combine(AppContext.BaseDirectory, "config", "gold-bands.csv"))
            .Skip(1)
            .Where(line => line.Length > 0)
            .Select(line => line.Split(','))
            .Select(c => (int.Parse(c[0], CultureInfo.InvariantCulture), $"{c[0]}-{c[1]}", double.Parse(c[3], CultureInfo.InvariantCulture) / double.Parse(c[15], CultureInfo.InvariantCulture)))];
        FishingTable table = ShippedConfig.Fishing;
        FishMarket market = FishMarket.Load(table);

        foreach ((int firstStage, string band, double perHour) in hunting)
        {
            FishingRod rod = table.Rods[0];
            foreach (FishingRod candidate in table.Rods)
            {
                if (ShippedConfig.Items.TryGet(candidate.ItemId, out ItemCatalogEntry? entry) && entry!.RequiredLevel <= firstStage)
                {
                    rod = candidate;
                }
            }
            double best = market.BestGoldPerHour(market.CatchesPerHour(table, rod, table.TypicalFightSeconds, perfect: false, withBait: false));
            output.WriteLine($"band {band}: typical {best / perHour:P1} of hunting");
            best.Should().BeGreaterThanOrEqualTo(perHour * 0.18, $"band {band} should earn at least 18% of hunting gold dry");
        }
    }

    private static uint[] Landed(FishingTable table, int rank)
    {
        DeterministicRandom random = new(1UL);
        BiomeKind[] biomes = Enum.GetValues<BiomeKind>();
        return [.. Enumerable.Range(0, 400_000)
            .Select(i => table.RollFish((WaterDepthTier)(1 + (i % 5)), i / 5 % 24, biomes[i / 120 % biomes.Length], rank, ref random))
            .Where(id => id != 0U)
            .Distinct()
            .Order()];
    }
}
