// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using Carbon.Contracts.Items.Smelting;
using Carbon.Desktop.Abstractions.World.Economy;
using Carbon.Desktop.Hud.Economy.Smelting;
using Carbon.Desktop.Hud.Windows.Stations;
using Carbon.Items.Catalog;
using Carbon.Items.Containers;
using Carbon.Items.Crafting;
using FluentAssertions;
using Xunit;

namespace Carbon.Desktop.Tests;

/// <summary>The furnace window says why it refused a transfer and why it stopped.</summary>
public sealed class FurnaceRefusalTests
{
    private static readonly ItemRules s_rules = ItemRules.LoadShippedDefaults();
    private static readonly SmeltingTable s_table = s_rules.RecipeCatalog.Smelting;

    [Theory]
    [InlineData("", 0, "coal", 1, "", 0, "furnace.stopped.no_ore")]
    [InlineData("copper_ore", 1, "", 0, "", 0, "furnace.stopped.no_fuel")]
    [InlineData("starfall_ore", 1, "wood_plank", 3, "", 0, "furnace.stopped.no_fuel")]
    [InlineData("starfall_ore", 1, "wood_plank", 4, "", 0, null)]
    [InlineData("copper_ore", 1, "coal", 1, "iron_ingot", 1, "furnace.stopped.output_other")]
    [InlineData("copper_ore", 1, "coal", 1, "copper_ingot", 9999, "furnace.stopped.output_full")]
    public void StoppedKey_AColdFurnace_SaysWhatItIsMissing(string ore, int ores, string fuel, int fuels, string ingot, int ingots, string? expected)
    {
        FurnaceView view = View(Id(ore), ores, Id(fuel), fuels, Id(ingot), ingots);

        FurnaceReadout.StoppedKey(view, s_table).Should().Be(expected);
        FurnaceReadout.StoppedKey(view with { IsLit = true }, s_table).Should().BeNull("a lit furnace has not stopped");
    }

    [Theory]
    [InlineData("", 0, "copper_ore", null)]
    [InlineData("copper_ore", 3, "copper_ore", null)]
    [InlineData("copper_ore", 3, "iron_ore", "furnace.error.slot_taken")]
    [InlineData("copper_ore", 20, "copper_ore", "furnace.error.slot_full")]
    public void PutRefusal_TheOreSlot_SaysWhyItCannotTakeTheStack(string held, int count, string offered, string? expected)
    {
        FurnaceView view = View(Id(held), count, 0, 0, 0, 0);

        FurnaceGestures.PutRefusal(view, FurnaceSlot.Input, Id(offered), 20).Should().Be(expected);
    }

    [Fact]
    public void TakeRefusal_NoSlotCanTakeTheItem_SaysTheBagIsFull()
    {
        ushort ore = Id("copper_ore");
        Span<ItemSlot> bag = new ItemSlot[PlayerInventoryLayout.TotalCapacity];
        bag[..PlayerInventoryLayout.BagLimit].Fill(new ItemSlot(Id("iron_ore"), 1));

        FurnaceGestures.TakeRefusal(bag, ore, 20).Should().Be("refusal.bag_full");

        bag[3] = new ItemSlot(ore, 19);
        FurnaceGestures.TakeRefusal(bag, ore, 20).Should().BeNull("a part stack of the same item has room");
    }

    private static ushort Id(string? code) => string.IsNullOrEmpty(code) ? (ushort)0 : (ushort)s_rules.ItemCatalog.ResolveId(code);

    private static FurnaceView View(ushort ore, int ores, ushort fuel, int fuels, ushort ingot, int ingots) =>
        new(0, 0, ore, (ushort)ores, fuel, (ushort)fuels, ingot, (ushort)ingots, 0, 0, 0f, 0f, false, DateTimeOffset.UnixEpoch);
}
