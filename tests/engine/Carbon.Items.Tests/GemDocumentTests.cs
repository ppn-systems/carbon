// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.IO;
using System.Text.Json.Nodes;
using Carbon.Items.Catalog;
using Carbon.Items.Containers;
using Carbon.Items.Definitions;
using Carbon.Items.Sockets;
using FluentAssertions;
using Xunit;

namespace Carbon.Items.Tests;

/// <summary>ADR-198: a <c>gems.json</c> that does not say which item is which gem is refused at load, naming the kind.</summary>
public sealed class GemDocumentTests
{
    private static readonly ItemRules s_rules = ItemRules.LoadShippedDefaults();

    [Fact]
    public void EveryKindAndLevel_HasItsOwnItem_AndComesBackFromIt()
    {
        foreach (GemKind kind in Enum.GetValues<GemKind>())
        {
            for (int level = 1; level <= Gem.Levels; level++)
            {
                Gem gem = Gem.Of(kind, level);
                uint item = s_rules.Gems.ItemOf(gem);

                s_rules.Gems.GemOf(item).Should().Be(gem);
                s_rules.Items.TryGet(item, out ItemArchetype? def).Should().BeTrue();
                def!.Code.Should().EndWith($"_{level}");
            }
        }

        s_rules.Gems.GemOf(s_rules.ItemCatalog.ResolveId("wood_sword")).Should().Be(default(Gem));
    }

    [Fact]
    public void AMissingKind_IsRefused_NamingIt() =>
        Refusal(gems => gems.RemoveAt(gems.Count - 1)).Should().Be("gems.json: is missing gem 'Onyx'.");

    [Fact]
    public void ADoubledKind_IsRefused_NamingIt() =>
        Refusal(gems => gems.Add(gems[0]!.DeepClone())).Should().Be("gems.json: names gem 'Ruby' twice.");

    [Fact]
    public void AKindWithoutItems_IsRefused_NamingIt() =>
        Refusal(gems => gems[5]!.AsObject().Remove("items")).Should().Be("gems.json: gem 'Citrine' needs 5 items, one for each level.");

    [Fact]
    public void AnUnknownItem_IsRefused_NamingIt() =>
        Refusal(gems => gems[0]!["items"]![1] = "no_such_stone")
            .Should().Be("gems.json: gem 'Ruby' names unknown item 'no_such_stone'.");

    [Fact]
    public void AnItemThatIsTwoGems_IsRefused_NamingIt() =>
        Refusal(gems => gems[1]!["items"]![0] = "ruby_1")
            .Should().Be("gems.json: gem 'Sapphire' uses item 'ruby_1', which is another gem already.");

    [Theory]
    [InlineData(0)]
    [InlineData(5)]
    public void ACutOfTheWrongNumberOfGems_IsRefused(int count) =>
        RefusalOf(document => document["cutCount"] = count).Should().Be("gems.json: needs cutCount from 1 to 4.");

    [Theory]
    [InlineData("[20, 60, 200]")]
    [InlineData("[20, 60, 200, 200]")]
    [InlineData("[-1, 60, 200, 600]")]
    public void CombineGold_ThatIsNotFourRisingValues_IsRefused(string values) =>
        RefusalOf(document => document["combineGold"] = JsonNode.Parse(values))
            .Should().Be("gems.json: needs 4 combineGold values from 0 to 1000000, one for each level made, each above the one before.");

    private static string Refusal(Action<JsonArray> spoil) => RefusalOf(document => spoil(document["gems"]!.AsArray()));

    private static string RefusalOf(Action<JsonNode> spoil)
    {
        JsonNode document = JsonNode.Parse(ItemRules.ReadShippedDocument("gems.json"))!;
        spoil(document);
        Action load = () => GemCatalog.LoadFromJson(document.ToJsonString(), s_rules.ItemCatalog);
        return load.Should().Throw<InvalidDataException>().Which.Message;
    }
}
