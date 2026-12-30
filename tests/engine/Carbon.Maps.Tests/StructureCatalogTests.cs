// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Text.Json.Nodes;
using Carbon.Contracts.Maps.Building;
using Carbon.Items.Definitions;
using Carbon.Maps.Building.Construction;
using Carbon.Maps.Building.Structures;
using FluentAssertions;
using Xunit;

namespace Carbon.Maps.Tests;

public sealed class StructureCatalogTests
{
    [Fact]
    public void LoadFromFile_RepositoryStructuresJson_DefinesEveryStructureTypeWithValidValues()
    {
        StructureCatalog catalog = ConstructionFixtures.Catalog;

        foreach (StructureKind type in Enum.GetValues<StructureKind>().Where(t => t != StructureKind.None))
        {
            catalog.TryGet(type, out StructureDefinition definition).Should().BeTrue($"{type} needs a definition");
            Enum.IsDefined(definition.Category).Should().BeTrue();
            Enum.IsDefined(definition.Material).Should().BeTrue();
            Enum.IsDefined(definition.Affordance).Should().BeTrue();
            definition.Cost.Should().NotBeEmpty($"{definition.Id} must cost materials");
            definition.Cost.Should().OnlyContain(c => c.Quantity > 0 && !string.IsNullOrWhiteSpace(c.ItemId));
            definition.WorkAmount.Should().BePositive();
            definition.HitPoints.Should().BePositive();
        }

        catalog.Rules.DeconstructRefundFraction.Should().Be(0.75f);
        catalog.Rules.DestroyedDropFraction.Should().BeLessThan(catalog.Rules.DeconstructRefundFraction);
    }

    [Fact]
    public void LoadFromFile_EveryMaterialCode_ExistsInShippedItemsJson()
    {
        ItemCatalog items = ItemCatalog.LoadFromJson(File.ReadAllText(Path.Combine(AppContext.BaseDirectory, "config", "items.json")));

        foreach (StructureDefinition definition in ConstructionFixtures.Catalog.Definitions)
        {
            foreach (MaterialCost cost in definition.Cost)
            {
                items.TryGetByCode(cost.ItemId, out _).Should().BeTrue($"{definition.Id} costs '{cost.ItemId}', which must be an item code in items.json");
            }
        }
    }

    [Fact]
    public void LoadEmbedded_MatchesRepositoryFile()
    {
        StructureCatalog embedded = StructureCatalog.LoadEmbedded();

        embedded.Definitions.Select(d => (d.Id, d.Type, d.WorkAmount, d.HitPoints))
            .Should().Equal(ConstructionFixtures.Catalog.Definitions.Select(d => (d.Id, d.Type, d.WorkAmount, d.HitPoints)));
        embedded.Rules.Should().Be(ConstructionFixtures.Catalog.Rules);
    }

    [Fact]
    public void Parse_UnknownEnumName_ThrowsFormatException()
    {
        const string json = """
            { "structures": [ { "id": "x", "type": "LaserWall", "category": "Wall", "material": "Wood",
              "cost": [ { "item": "planks", "qty": 1 } ], "work": 1, "hitPoints": 1, "affordance": "Light" } ] }
            """;

        Action parse = () => StructureCatalog.Parse(json);

        parse.Should().Throw<FormatException>().WithMessage("*LaserWall*");
    }

    [Fact]
    public void Parse_DuplicateType_ThrowsFormatException()
    {
        const string entry = """
            { "id": "ID", "type": "WoodWall", "category": "Wall", "material": "Wood",
              "cost": [ { "item": "planks", "qty": 1 } ], "work": 1, "hitPoints": 1, "affordance": "Light" }
            """;
        string json = "{ \"structures\": [" + entry.Replace("ID", "a", StringComparison.Ordinal) + "," + entry.Replace("ID", "b", StringComparison.Ordinal) + "] }";

        Action parse = () => StructureCatalog.Parse(json);

        parse.Should().Throw<FormatException>().WithMessage("*WoodWall*");
    }

    [Theory]
    [InlineData("id", null, "Missing or empty string property 'id'.")]
    [InlineData("type", "\"None\"", "Structure 'x' cannot use type None.")]
    [InlineData("category", "\"1\"", "Structure 'x' has unknown category '1'.")]
    [InlineData("material", null, "Missing or empty string property 'material'.")]
    [InlineData("affordance", "\"Soft\"", "Structure 'x' has unknown affordance 'Soft'.")]
    [InlineData("passability", "\"Flying\"", "Structure 'x' has unknown passability 'Flying'.")]
    [InlineData("cost", "[{\"qty\":1}]", "Missing or empty string property 'item'.")]
    [InlineData("cost", "[{\"item\":\"planks\"}]", "Structure 'x' has a non-positive quantity for 'planks'.")]
    [InlineData("size", "[1]", "Structure 'x' size must be [width, height].")]
    [InlineData("size", "[0,1]", "Structure 'x' footprint must be between 1 and {side} tiles per side.")]
    [InlineData("work", "0", "Structure 'x' must have positive work and hitPoints.")]
    [InlineData("hitPoints", null, "Structure 'x' must have positive work and hitPoints.")]
    [InlineData("toolTier", "256", "Structure 'x' toolTier is out of range.")]
    [InlineData("interactionOffset", "1", "Structure 'x' interactionOffset must be [dx, dy].")]
    [InlineData("supportOverlayRadius", "-1", "Structure 'x' supportOverlayRadius must be non-negative.")]
    [InlineData("doorOpenTicks", "0", "Structure 'x' doorOpenTicks must be positive.")]
    [InlineData("coverFraction", "1.5", "'coverFraction' must be between 0 and 1 (was 1.5).")]
    [InlineData("trapDamage", "-1", "Structure 'x' trapDamage must be non-negative.")]
    [InlineData("cosiness", "6", "Structure 'x' cosiness must be between 0 and 5.")]
    [InlineData("lightRadius", "33", "Structure 'x' lightRadius must be between 0 and 32.")]
    public void Parse_BadDefinitionValue_RefusesWithItsMessage(string key, string? value, string message)
    {
        ArgumentNullException.ThrowIfNull(message);
        JsonObject entry = Entry();
        if (value is null)
        {
            entry.Remove(key);
        }
        else
        {
            entry[key] = JsonNode.Parse(value);
        }

        Action parse = () => StructureCatalog.Parse(new JsonObject { ["structures"] = new JsonArray(entry) }.ToJsonString());

        parse.Should().Throw<FormatException>().Which.Message.Should()
            .Be(message.Replace("{side}", ConstructionSite.MaxFootprintSide.ToString(CultureInfo.InvariantCulture), StringComparison.Ordinal));
    }

    [Theory]
    [InlineData("{ \"builderWorkPerSecond\": 0, \"structures\": [] }", "'builderWorkPerSecond' must be positive.")]
    [InlineData("{ \"destroyedDropFraction\": -1 }", "'destroyedDropFraction' must be between 0 and 1 (was -1).")]
    [InlineData("{ \"structures\": {} }", "structures.json must contain a 'structures' array.")]
    public void Parse_BadDocument_RefusesWithItsMessage(string json, string message)
    {
        Action parse = () => StructureCatalog.Parse(json);

        parse.Should().Throw<FormatException>().Which.Message.Should().Be(message);
    }

    [Fact]
    public void Parse_DuplicateId_RefusesWithItsMessage()
    {
        JsonObject second = Entry();
        second["type"] = "WoodDoor";

        Action parse = () => StructureCatalog.Parse(new JsonObject { ["structures"] = new JsonArray(Entry(), second) }.ToJsonString());

        parse.Should().Throw<FormatException>().Which.Message.Should().Be("Structure id 'x' is defined more than once.");
    }

    private static JsonObject Entry() => JsonNode.Parse("""
        { "id": "x", "type": "WoodWall", "category": "Wall", "material": "Wood",
          "cost": [ { "item": "planks", "qty": 1 } ], "work": 1, "hitPoints": 1, "affordance": "Light" }
        """)!.AsObject();
}
