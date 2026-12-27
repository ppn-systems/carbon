// Copyright (c) 2026 PPN Systems. All rights reserved.

using System.IO;
using System.Linq;
using System.Text.Json;
using Carbon.Contracts.Items.Inventory;
using Carbon.Items.Catalog;
using Carbon.Items.Definitions;
using Carbon.Testing;
using FluentAssertions;
using Xunit;

namespace Carbon.Items.Tests;

/// <summary>What is drunk and how long the next consumable waits, by the shipped catalog.</summary>
public sealed class ConsumableRulesTests
{
    private static readonly ItemRules s_rules = ItemRules.LoadShippedDefaults();

    [Fact]
    public void IsDrink_ShippedCatalog_IsTheConsumablesTaggedPotion()
    {
        ItemCatalogEntry[] items = s_rules.ItemCatalog.All.ToArray();
        ItemCatalogEntry[] tagged = [.. items.Where(i => i.Category == ItemCategory.Consumable && i.Tags.Contains("potion"))];

        tagged.Should().NotBeEmpty().And.OnlyContain(i => ConsumableRules.IsDrink(i));
        items.Count(ConsumableRules.IsDrink).Should().Be(tagged.Length);
    }

    [Theory]
    [InlineData(ConsumableUseKind.None, 0f)]
    [InlineData(ConsumableUseKind.Dose, 1.5f)]
    [InlineData(ConsumableUseKind.SkillScroll, 0.75f)]
    [InlineData(ConsumableUseKind.TamingTreat, 1f)]
    [InlineData(ConsumableUseKind.TreasureMap, 1.5f)]
    public void SecondsAfter_EachUse_IsTheServersWait(ConsumableUseKind use, float seconds) =>
        ConsumableCooldown.SecondsAfter(use).Should().Be(seconds);

    [Fact]
    public void UseOf_TheBaitOfPetsJson_IsATreat()
    {
        using JsonDocument pets = JsonDocument.Parse(File.ReadAllText(Path.Combine(RepositoryPaths.ConfigDirectory, "pets.json")));
        uint treat = pets.RootElement.GetProperty("treatItem").GetUInt32();

        s_rules.Items.TryGet(treat, out ItemArchetype? item).Should().BeTrue();
        s_rules.ItemCatalog.TryGet(treat, out ItemCatalogEntry? entry).Should().BeTrue();
        ConsumableRules.UseOf(item!, entry!).Should().Be(ConsumableUseKind.TamingTreat, "the client knows the bait by its tag");
    }
}
