// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Text.Json;
using Carbon.Economy.Trading;
using Carbon.Economy.Treasure;
using Carbon.Primitives.Random;
using FluentAssertions;
using Xunit;
using Xunit.Abstractions;

namespace Carbon.Economy.Tests;

/// <summary>The server-only treasure table (ADR-088): what it rejects, what a treasure is worth and how often a map drops.</summary>
public sealed class TreasureTableTests(ITestOutputHelper output)
{
    private const int Rolls = 40_000;

    /// <summary>Casts an hour of fishing at the shipped waits, counting the reel.</summary>
    private const double CastsPerHour = 400d;

    private static readonly string s_json = ShippedConfig.Read("treasure.json");

    [Theory]
    [InlineData("\"item\": \"old_treasure_map\"", "\"item\": \"no_such_map\"", "unknown item")]
    [InlineData("\"circleRadiusTiles\": 24", "\"circleRadiusTiles\": 2", "circleRadiusTiles")]
    [InlineData("\"nearTiles\": 18", "\"nearTiles\": 4", "find < veryNear < near")]
    [InlineData("\"minGuards\": 2", "\"minGuards\": 0", "guards")]
    public void LoadFromJson_BrokenDocument_IsRejected(string find, string replace, string problem)
    {
        ArgumentNullException.ThrowIfNull(find);
        s_json.Should().Contain(find, "the case must change the shipped document");
        string broken = s_json.Replace(find, replace, StringComparison.Ordinal);

        Action load = () => TreasureTable.LoadFromJson(broken, ShippedConfig.Items);

        load.Should().Throw<InvalidDataException>().WithMessage($"*{problem}*");
    }

    [Fact]
    public void Roll_ShippedMaps_AreWorthAboutThirtyMinutesOfHuntingTheirTier()
    {
        // ADR-088 D7. A tier spans two bands of the balance report; hunting earns monster gold plus what the loot sells for.
        double[] perHour = [.. File.ReadAllLines(Path.Combine(AppContext.BaseDirectory, "config", "gold-bands.csv"))
            .Skip(1)
            .Where(line => line.Length > 0)
            .Select(line => line.Split(','))
            .Select(c => (Number(c[3]) + Number(c[4])) / Number(c[15]))];
        TreasureTable table = TreasureTable.LoadFromJson(s_json, ShippedConfig.Items);
        table.Maps.Length.Should().Be(3);
        perHour.Should().HaveCount(table.Maps.Length * 2);

        double[] values = AverageValues(table);

        for (int i = 0; i < values.Length; i++)
        {
            double halfHour = (perHour[2 * i] + perHour[(2 * i) + 1]) / 2d / 2d;
            output.WriteLine($"tier {i + 1}: treasure {values[i]:0} gold, 30 min of hunting {halfHour:0} gold");
            values[i].Should().BeInRange(halfHour * 0.75, halfHour * 1.25, "tier {0}", i + 1);
        }
    }

    [Fact]
    public void DropChances_ShippedSources_GiveAboutOneMapInTwoHoursOfHuntingOrFishing()
    {
        // ADR-088 D7. Kills an hour come from the balance report; the elite share from the spawn table, half way out by day.
        string[][] levels = [.. File.ReadAllLines(Path.Combine(AppContext.BaseDirectory, "config", "levels.csv"))
            .Skip(1)
            .Where(line => line.Length > 0)
            .Select(line => line.Split(','))];
        double killsPerHour = levels.Sum(c => Number(c[5])) / levels.Sum(c => Number(c[4]));
        TreasureDocument settings = TreasureTable.LoadFromJson(s_json, ShippedConfig.Items).Settings;

        double hunting = killsPerHour * EliteShare() * settings.EliteMapChance;
        double fishing = CastsPerHour * settings.FishingMapChance;
        output.WriteLine($"{killsPerHour:0.0} kills/h, {hunting:0.00} maps/h hunting, {fishing:0.00} maps/h fishing");

        hunting.Should().BeInRange(0.35, 0.65);
        fishing.Should().BeInRange(0.35, 0.65);
    }

    private static double EliteShare()
    {
        using JsonDocument spawning = JsonDocument.Parse(ShippedConfig.Read("spawning.json"), new JsonDocumentOptions { CommentHandling = JsonCommentHandling.Skip });
        return spawning.RootElement.GetProperty("ranks").GetProperty("normal").GetProperty("chances").EnumerateArray()
            .Where(c => c.GetProperty("rank").GetString() is "Elite" or "Champion" or "Mythic")
            .Sum(c => c.GetProperty("base").GetDouble() + (0.5 * c.GetProperty("distance").GetDouble()));
    }

    // The best price any trader pays; a next-tier map is worth the treasure it leads to.
    private static double[] AverageValues(TreasureTable table)
    {
        PriceBook prices = new(ShippedConfig.Items, ShippedConfig.Economy, ShippedConfig.CraftingFees);
        GameEconomy economy = GameEconomy.LoadFromDirectory(Path.Combine(AppContext.BaseDirectory, "config"));
        long Sale(uint itemId) => economy.Traders!.Profiles.Aggregate(
            prices.GetSellPrice(itemId), (best, trader) => Math.Max(best, prices.GetSellPrice(itemId, trader)));

        double[] values = new double[table.Maps.Length];
        TreasureDrop[] drops = new TreasureDrop[TreasureTable.MaxDrops];
        for (int i = table.Maps.Length - 1; i >= 0; i--)
        {
            DeterministicRandom random = new(1234UL + (ulong)i);
            double total = 0d;
            for (int roll = 0; roll < Rolls; roll++)
            {
                int count = table.Roll(table.Maps[i], ref random, drops, out long gold);
                total += gold;
                for (int d = 0; d < count; d++)
                {
                    bool nextMap = i + 1 < values.Length && drops[d].ItemId == table.Maps[i + 1].ItemId;
                    total += nextMap ? values[i + 1] : Sale(drops[d].ItemId) * drops[d].Quantity;
                }
            }

            values[i] = total / Rolls;
        }

        return values;
    }

    private static double Number(string text) => double.Parse(text, CultureInfo.InvariantCulture);
}
