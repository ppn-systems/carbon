// Copyright (c) 2026 PPN Systems. All rights reserved.

using Carbon.Contracts.Items.Smelting;
using Carbon.Items.Catalog;
using Carbon.Items.Containers;
using Carbon.Items.Crafting;
using Carbon.Items.Smelting;
using Carbon.Maps.Building.Furnaces;
using FluentAssertions;
using Xunit;

namespace Carbon.Items.Tests;

/// <summary>What may go into which furnace slot, and how stacks go in and come out (ADR-053).</summary>
public sealed class FurnaceSlotRulesTests
{
    private const int MaxStack = 20;

    private static readonly ItemRules s_rules = ItemRules.LoadShippedDefaults();
    private static readonly SmeltingTable s_table = s_rules.RecipeCatalog.Smelting;

    /// <summary>What the slot under test holds before the put.</summary>
    public enum Before
    {
        /// <summary>Nothing.</summary>
        Empty,

        /// <summary>Three of the item put.</summary>
        Same,

        /// <summary>Three of another item.</summary>
        Other,

        /// <summary>A full stack of the item put.</summary>
        Full,

        /// <summary>Three of the item put, while a smelt is under way.</summary>
        Smelting,
    }

    [Theory]
    [InlineData(FurnaceSlot.Input, "copper_ore", Before.Empty, 5)]
    [InlineData(FurnaceSlot.Input, "copper_ore", Before.Same, 5)]
    [InlineData(FurnaceSlot.Input, "copper_ore", Before.Other, 0)]
    [InlineData(FurnaceSlot.Input, "copper_ore", Before.Full, 0)]
    [InlineData(FurnaceSlot.Input, "copper_ore", Before.Smelting, 5)]
    [InlineData(FurnaceSlot.Fuel, "coal", Before.Empty, 5)]
    [InlineData(FurnaceSlot.Fuel, "coal", Before.Same, 5)]
    [InlineData(FurnaceSlot.Fuel, "coal", Before.Other, 0)]
    [InlineData(FurnaceSlot.Fuel, "coal", Before.Full, 0)]
    [InlineData(FurnaceSlot.Fuel, "coal", Before.Smelting, 5)]
    [InlineData(FurnaceSlot.Output, "copper_ingot", Before.Empty, 0)]
    [InlineData(FurnaceSlot.Output, "copper_ingot", Before.Same, 0)]
    [InlineData(FurnaceSlot.Output, "copper_ingot", Before.Other, 0)]
    [InlineData(FurnaceSlot.Output, "copper_ingot", Before.Full, 0)]
    [InlineData(FurnaceSlot.Output, "copper_ingot", Before.Smelting, 0)]
    public void Put_EachSlot_TakesWhatFitsAndOtherwiseChangesNothing(FurnaceSlot slot, string item, Before before, int moved)
    {
        ushort itemId = Id(item);
        FurnaceState furnace = Holding(slot, itemId, before);
        FurnaceState untouched = furnace;

        _ = FurnaceSlotRules.Put(ref furnace, slot, itemId, 5, MaxStack, s_table, out int took);

        took.Should().Be(moved);
        if (moved == 0)
        {
            furnace.Should().Be(untouched);
        }
        else
        {
            FurnaceSlotRules.Held(in furnace, slot).Should().Be((itemId, (ushort)(FurnaceSlotRules.Held(in untouched, slot).Count + moved)));
        }
    }

    [Theory]
    [InlineData(FurnaceSlot.Input, "coal", FurnaceSlotCheck.NotSmeltable)]
    [InlineData(FurnaceSlot.Input, "copper_ingot", FurnaceSlotCheck.NotSmeltable)]
    [InlineData(FurnaceSlot.Fuel, "copper_ore", FurnaceSlotCheck.NotFuel)]
    [InlineData(FurnaceSlot.Output, "coal", FurnaceSlotCheck.OutputOnly)]
    public void Put_AnItemTheSlotDoesNotUse_IsRefused(FurnaceSlot slot, string item, FurnaceSlotCheck expected)
    {
        FurnaceState furnace = default;

        FurnaceSlotRules.Put(ref furnace, slot, Id(item), 1, MaxStack, s_table, out int moved).Should().Be(expected);
        moved.Should().Be(0);
        furnace.Should().Be(default(FurnaceState));
    }

    [Fact]
    public void Put_IntoAnEmptyInput_EndsTheSmeltUnderWayAndKeepsTheCharge()
    {
        FurnaceState furnace = new() { FuelCharge = 1, FuelChargeMax = 1, IsSmelting = true, ProgressTicks = 80 };

        FurnaceSlotRules.Put(ref furnace, FurnaceSlot.Input, Id("starfall_ore"), 1, MaxStack, s_table, out int moved);
        moved.Should().Be(1);

        furnace.IsSmelting.Should().BeFalse();
        furnace.ProgressTicks.Should().Be(0);
        furnace.FuelCharge.Should().Be(1);
    }

    [Fact]
    public void Put_MoreThanTheStackHasRoomFor_FillsIt()
    {
        FurnaceState furnace = new() { InputItemId = Id("copper_ore"), InputCount = MaxStack - 2 };

        FurnaceSlotRules.Put(ref furnace, FurnaceSlot.Input, Id("copper_ore"), 9, MaxStack, s_table, out int moved);
        moved.Should().Be(2);
        furnace.InputCount.Should().Be(MaxStack);
    }

    [Theory]
    [InlineData(FurnaceSlot.Input)]
    [InlineData(FurnaceSlot.Fuel)]
    [InlineData(FurnaceSlot.Output)]
    public void Take_SomeAndThenTheRest_ForgetsTheItemOfAnEmptySlot(FurnaceSlot slot)
    {
        FurnaceState furnace = new() { InputItemId = 7, InputCount = 4, FuelItemId = 7, FuelCount = 4, OutputItemId = 7, OutputCount = 4 };

        FurnaceSlotRules.Take(ref furnace, slot, 3);
        FurnaceSlotRules.Held(in furnace, slot).Should().Be((7, 1));

        FurnaceSlotRules.Take(ref furnace, slot, 1);
        FurnaceSlotRules.Held(in furnace, slot).Should().Be((0, 0));
    }

    [Fact]
    public void EmptyOut_GivesTheThreeStacksAndLeavesAFurnaceAsNew()
    {
        FurnaceState furnace = new()
        {
            InputItemId = 1,
            InputCount = 2,
            OutputItemId = 3,
            OutputCount = 4,
            FuelCharge = 5,
            FuelChargeMax = 8,
            IsSmelting = true,
            ProgressTicks = 9,
        };

        FurnaceContents contents = FurnaceSlotRules.EmptyOut(ref furnace);

        contents.Should().Be(new FurnaceContents(new ItemSlot(1, 2), ItemSlot.Empty, new ItemSlot(3, 4)));
        furnace.Should().Be(default(FurnaceState));
    }

    [Theory]
    [InlineData("copper_ore", FurnaceSlot.Input)]
    [InlineData("coal", FurnaceSlot.Fuel)]
    [InlineData("wood_log", FurnaceSlot.Input)]
    [InlineData("copper_ingot", null)]
    public void SlotFor_AnItem_IsTheSlotItBelongsIn(string item, FurnaceSlot? slot) =>
        FurnaceSlotRules.SlotFor(Id(item), s_table).Should().Be(slot);

    private static ushort Id(string code) => (ushort)s_rules.ItemCatalog.ResolveId(code);

    private static FurnaceState Holding(FurnaceSlot slot, ushort itemId, Before before)
    {
        (ushort held, ushort count) = before switch
        {
            Before.Same or Before.Smelting => (itemId, (ushort)3),
            Before.Other => (Id("iron_ore"), (ushort)3),
            Before.Full => (itemId, (ushort)MaxStack),
            Before.Empty => ((ushort)0, (ushort)0),
            _ => ((ushort)0, (ushort)0),
        };
        FurnaceState furnace = slot switch
        {
            FurnaceSlot.Input => new() { InputItemId = held, InputCount = count },
            FurnaceSlot.Fuel => new() { FuelItemId = held, FuelCount = count },
            FurnaceSlot.Output => new() { OutputItemId = held, OutputCount = count },
            _ => default,
        };
        if (before == Before.Smelting)
        {
            furnace.IsSmelting = true;
            furnace.ProgressTicks = 40;
        }

        return furnace;
    }
}
