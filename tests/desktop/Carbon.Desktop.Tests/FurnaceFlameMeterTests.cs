// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using Carbon.Desktop.Abstractions.World.Smelting;
using Carbon.Desktop.Rendering.Hud.Smelting;
using Carbon.Items.Catalog;
using Carbon.Items.Smelting;
using FluentAssertions;
using Xunit;

namespace Carbon.Desktop.Tests;

/// <summary>The furnace window's flame meter drains by the smelting ore's fuel cost (ADR-053).</summary>
public sealed class FurnaceFlameMeterTests
{
    private static readonly ItemRules s_rules = ItemRules.LoadShippedDefaults();
    private static readonly SmeltingTable s_table = s_rules.RecipeCatalog.Smelting;

    [Fact]
    public void FlameShare_HalfwayThroughASmelt_DrainsByTheOresFuelCost()
    {
        DateTimeOffset start = DateTimeOffset.UnixEpoch;

        // One coal (8 units) burning; halfway through a copper ingot (1 unit) and a starfall ingot (4 units).
        float copper = FurnaceModalWidget.FlameShare(Lit("copper_ore", 5f, start), s_table, start.AddSeconds(2.5));
        float starfall = FurnaceModalWidget.FlameShare(Lit("starfall_ore", 32f, start), s_table, start.AddSeconds(16));

        copper.Should().BeApproximately(7.5f / 8f, 1e-3f);
        starfall.Should().BeApproximately(6f / 8f, 1e-3f, "a starfall ingot burns four times the fuel of a copper ingot");
        FurnaceModalWidget.FlameShare(Lit("copper_ore", 5f, start) with { IsLit = false }, s_table, start.AddSeconds(2.5))
            .Should().Be(1f, "an unlit furnace burns nothing");
    }

    private static FurnaceView Lit(string ore, float smeltSeconds, DateTimeOffset at) => new(
        0, 0, (ushort)s_rules.ItemCatalog.ResolveId(ore), 1, 0, 0, 0, 0, 8, 8, 0f, smeltSeconds, true, at);
}
