// Copyright (c) 2026 PPN Systems. All rights reserved.

using System.Collections.Generic;
using System.Linq;
using Carbon.Desktop.Abstractions.Configuration.Synced;
using Carbon.Desktop.Hud.Inventory;
using Carbon.Items.Containers;
using FluentAssertions;
using Xunit;

namespace Carbon.Desktop.Tests;

/// <summary>The tooltip of a cooked dish says which buff it gives and for how long (ADR-029).</summary>
public sealed class FoodBuffTooltipTests
{
    private static readonly SyncedItemCatalog s_items = new();

    [Theory]
    [InlineData("tomato_soup", "Buff: Vigor (5 min)")]
    [InlineData("spiced_hunter_roast", "Buff: Hearty Meal (15 min)")]
    [InlineData("moonflower_elixir", "Buff: Focus (10 min)")]
    public void Tooltip_CookedDish_ShowsItsBuffAndMinutes(string code, string line)
    {
        ItemSlot slot = new(s_items.Rules.ItemCatalog.ResolveId(code), 1);
        List<ItemTooltipLine> lines = [];

        ItemTooltipBuilder.Build(s_items, in slot, 0, 1, lines);

        lines.Select(l => l.Text).Should().Contain(line);
    }

    [Fact]
    public void Tooltip_RawFood_NamesNoBuff()
    {
        ItemSlot slot = new(s_items.Rules.ItemCatalog.ResolveId("berries"), 1);
        List<ItemTooltipLine> lines = [];

        ItemTooltipBuilder.Build(s_items, in slot, 0, 1, lines);

        lines.Select(l => l.Text).Should().NotContain(t => t.StartsWith("Buff:", System.StringComparison.Ordinal));
    }
}
