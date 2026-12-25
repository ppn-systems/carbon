// Copyright (c) 2026 PPN Systems. All rights reserved.

using Carbon.Items.Catalog;
using Carbon.Items.Containers;
using Carbon.Items.Definitions;
using FluentAssertions;
using Xunit;

namespace Carbon.Items.Tests;

/// <summary>A new stack wears from full, and one that never wears carries no durability.</summary>
public sealed class FreshStackTests
{
    private static readonly ItemRules s_rules = ItemRules.LoadShippedDefaults();

    [Theory]
    [InlineData("stone_pickaxe")]
    [InlineData("wood_log")]
    public void FreshStack_CarriesTheItemsFullDurability(string code)
    {
        uint itemId = s_rules.ItemCatalog.ResolveId(code);
        s_rules.Items.TryGet(itemId, out ItemArchetype? def).Should().BeTrue();

        ItemSlot stack = s_rules.FreshStack(itemId, 3);

        stack.Should().Be(new ItemSlot(itemId, 3, Durability: def!.MaxDurability));
    }

    [Fact]
    public void FreshStack_OfAToolThatWears_IsNotZeroDurability() =>
        s_rules.FreshStack(s_rules.ItemCatalog.ResolveId("stone_pickaxe"), 1).Durability.Should().BeGreaterThan(0f);
}
