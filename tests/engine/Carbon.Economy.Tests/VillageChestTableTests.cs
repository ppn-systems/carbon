// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.IO;
using System.Text.Json.Nodes;
using Carbon.Economy.Chests;
using Carbon.Items.Catalog;
using Carbon.Testing;
using FluentAssertions;
using Xunit;

namespace Carbon.Economy.Tests;

/// <summary>What <c>village_chests.json</c> is refused for.</summary>
public sealed class VillageChestTableTests
{
    [Theory]
    [InlineData("house", "loot.0.item", "\"no_such_item\"", "house chest names unknown item 'no_such_item'")]
    [InlineData("smithy", "loot", "[]", "a smithy chest needs things to hold")]
    [InlineData("store", "loot.0.weight", "0", "store chest entry 'bread' is invalid")]
    [InlineData("oreExchange", "loot.0.max", "1", "oreExchange chest entry 'stone_chunk' is invalid")]
    [InlineData("foodMarket", "chancePercent", "101", "foodMarket chancePercent must be 0..100")]
    [InlineData("shrine", "maxRolls", "28", "shrine rolls must be 1..27")]
    [InlineData("shrine", "maxUpgradeLevel", "0", "shrine needs upgradeChancePercent 0..100 and, with a chance, maxUpgradeLevel 1..9")]
    [InlineData("smithy", "enchantRankWeights", "[1]", "smithy needs 5 enchantRankWeights, at least one above 0")]
    public void LoadFromJson_BadBuilding_RefusesAndNamesTheFile(string building, string path, string value, string problem)
    {
        JsonNode document = Shipped();
        ArgumentNullException.ThrowIfNull(building);
        ArgumentNullException.ThrowIfNull(path);
        string[] steps = path.Split('.');
        JsonNode node = document[building]!;
        for (int i = 0; i < steps.Length - 1; i++)
        {
            node = int.TryParse(steps[i], out int index) ? node[index]! : node[steps[i]]!;
        }

        node[steps[^1]] = JsonNode.Parse(value);

        Action load = () => VillageChestTable.LoadFromJson(document.ToJsonString(), ItemRules.LoadShippedDefaults().ItemCatalog);

        load.Should().Throw<InvalidDataException>().WithMessage($"village_chests.json: {problem}.");
    }

    [Theory]
    [InlineData("emptyVillagePercent", 101, "emptyVillagePercent must be 0..100")]
    [InlineData("maxStockedChests", 1, "stocked chests must be 1..64")]
    public void LoadFromJson_BadVillageLimit_RefusesAndNamesTheFile(string key, int value, string problem)
    {
        JsonNode document = Shipped();
        document[key] = value;

        Action load = () => VillageChestTable.LoadFromJson(document.ToJsonString(), ItemRules.LoadShippedDefaults().ItemCatalog);

        load.Should().Throw<InvalidDataException>().WithMessage($"village_chests.json: {problem}.");
    }

    private static JsonNode Shipped() => JsonNode.Parse(File.ReadAllText(RepositoryPaths.ConfigFile(VillageChestTable.FileName)))!;
}
