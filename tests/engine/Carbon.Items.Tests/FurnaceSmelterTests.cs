// Copyright (c) 2026 PPN Systems. All rights reserved.

using Carbon.Items.Catalog;
using Carbon.Items.Smelting;
using Carbon.Maps.Building.Furnaces;
using FluentAssertions;
using Xunit;

namespace Carbon.Items.Tests;

/// <summary>
/// The furnace smelt rules (ADR-053), stepped one tick at a time against the shipped <c>recipes.json</c>: copper ore
/// smelts in 6 s at 2 ore per ingot, coal burns for 8 smelts, steel takes coal flux and two smelts of fuel.
/// </summary>
public sealed class FurnaceSmelterTests
{
    private const ushort TickRate = 30;
    private static readonly ItemRules s_rules = ItemRules.LoadShippedDefaults();
    private static readonly SmeltingTable s_table = s_rules.RecipeCatalog.Smelting;

    [Fact]
    public void Furnace_SmeltsOneIngotPerSmeltTime_ConsumingFuel()
    {
        FurnaceState furnace = Loaded("copper_ore", 4, "coal", 1);
        int copperTicks = 6 * TickRate;

        for (int t = 1; t < copperTicks; t++)
        {
            FurnaceSmelter.Advance(ref furnace, s_table, TickRate).Should().Be(FurnaceStep.Smelting, $"tick {t} is inside the first 6 s smelt");
        }

        furnace.FuelCount.Should().Be(0, "the first smelt burned the only coal");
        furnace.FuelCharge.Should().Be(8, "one coal burns for 8 smelts, spent when the smelt completes");
        furnace.OutputCount.Should().Be(0);

        FurnaceSmelter.Advance(ref furnace, s_table, TickRate).Should().Be(FurnaceStep.Produced);
        furnace.OutputItemId.Should().Be(Id("copper_ingot"));
        furnace.OutputCount.Should().Be(1);
        furnace.InputCount.Should().Be(2, "one ingot takes two ore");
        furnace.FuelCharge.Should().Be(7, "one smelt of the coal's charge is spent");

        Run(ref furnace, copperTicks);
        furnace.OutputCount.Should().Be(2);
        furnace.InputCount.Should().Be(0);
        furnace.InputItemId.Should().Be(0);
        furnace.FuelCharge.Should().Be(6, "two smelts spent; the rest of the coal stays burning for the next load");
    }

    [Fact]
    public void Furnace_SteelTakesCoalFluxAndTwiceTheFuel()
    {
        FurnaceState furnace = Loaded("iron_ingot", 1, "coal", 2);

        Run(ref furnace, 20 * TickRate);

        furnace.OutputItemId.Should().Be(Id("steel_ingot"));
        furnace.OutputCount.Should().Be(1);
        furnace.FuelCount.Should().Be(0, "one coal burned as fuel and one went into the steel as flux");
        furnace.FuelCharge.Should().Be(6, "steel burns two smelts of the coal's eight");
    }

    [Fact]
    public void Furnace_StopsWhenFuelOrInputRunsOut()
    {
        // Fuel runs out: one plank (1 smelt) for four ore (2 smelts).
        FurnaceState starved = Loaded("copper_ore", 4, "wood_plank", 1);
        Run(ref starved, 6 * TickRate);
        starved.OutputCount.Should().Be(1);
        FurnaceSmelter.Advance(ref starved, s_table, TickRate).Should().Be(FurnaceStep.NoFuel);
        starved.IsSmelting.Should().BeFalse();
        starved.InputCount.Should().Be(2, "the ore that could not be smelted stays in the furnace");
        FurnaceSmelter.CanProgress(in starved, s_table).Should().BeFalse();

        // Input runs out: plenty of coal, one ingot's worth of ore.
        FurnaceState emptied = Loaded("iron_ore", 2, "coal", 3);
        Run(ref emptied, 10 * TickRate);
        emptied.OutputCount.Should().Be(1);
        FurnaceSmelter.Advance(ref emptied, s_table, TickRate).Should().Be(FurnaceStep.Idle);
        emptied.FuelCount.Should().Be(2, "no fuel is burned once the input is gone");
        FurnaceSmelter.CanProgress(in emptied, s_table).Should().BeFalse();

        // Not smeltable at all: a log of wood in the input with no fuel never starts.
        FurnaceState unfuelled = Loaded("wood_log", 1, null, 0);
        FurnaceSmelter.Advance(ref unfuelled, s_table, TickRate).Should().Be(FurnaceStep.NoFuel);
    }

    [Fact]
    public void Furnace_OutputFull_PausesWithoutLosingItems()
    {
        FurnaceState furnace = Loaded("copper_ore", 4, "coal", 1);
        furnace.OutputItemId = Id("copper_ingot");
        furnace.OutputCount = 99;

        for (int t = 0; t < 10 * TickRate; t++)
        {
            FurnaceSmelter.Advance(ref furnace, s_table, TickRate).Should().Be(FurnaceStep.OutputBlocked);
        }

        furnace.OutputCount.Should().Be(99, "the output never overflows its stack");
        furnace.InputCount.Should().Be(4, "no ore is spent while paused");
        furnace.FuelCount.Should().Be(1, "no fuel is burned while paused");

        furnace.OutputCount = 0; // the player takes the ingots
        furnace.OutputItemId = 0;
        Run(ref furnace, 6 * TickRate);
        furnace.OutputCount.Should().Be(1, "smelting resumes once there is room");

        FurnaceState foreign = Loaded("copper_ore", 2, "coal", 1);
        foreign.OutputItemId = Id("iron_ingot");
        foreign.OutputCount = 1;
        FurnaceSmelter.Advance(ref foreign, s_table, TickRate).Should().Be(FurnaceStep.OutputBlocked, "another item in the output slot is never overwritten");
        foreign.OutputItemId.Should().Be(Id("iron_ingot"));
    }

    [Fact]
    public void Furnace_InputTakenMidSmelt_KeepsTheBurnedCharge()
    {
        FurnaceState furnace = Loaded("copper_ore", 2, "coal", 1);
        Run(ref furnace, TickRate);
        furnace.IsSmelting.Should().BeTrue();

        furnace.InputCount = 0;
        furnace.InputItemId = 0;
        FurnaceSmelter.Advance(ref furnace, s_table, TickRate).Should().Be(FurnaceStep.Idle);

        furnace.IsSmelting.Should().BeFalse();
        furnace.ProgressTicks.Should().Be(0);
        furnace.FuelCharge.Should().Be(8, "the coal already burned is not lost; the next smelt uses it");
    }

    [Fact]
    public void SmeltingTable_ShippedRecipes_FollowTheLadderTimes()
    {
        SmeltSeconds("copper_ore").Should().Be(6f);
        SmeltSeconds("iron_ore").Should().Be(10f);
        SmeltSeconds("iron_ingot").Should().Be(20f, "steel takes twice iron's time");
        SmeltSeconds("silverthorn_ore").Should().BeGreaterThan(10f);
        SmeltSeconds("emberite_ore").Should().BeGreaterThan(SmeltSeconds("silverthorn_ore"));
        SmeltSeconds("starfall_ore").Should().BeGreaterThan(SmeltSeconds("emberite_ore"));

        s_table.FuelSmeltsOf(Id("wood_log")).Should().Be(2);
        s_table.FuelSmeltsOf(Id("wood_plank")).Should().Be(1);
        s_table.FuelSmeltsOf(Id("coal")).Should().Be(8);
        s_table.FuelSmeltsOf(Id("charcoal")).Should().Be(6);
        s_table.TryGetByInput(Id("wood_log"), out SmeltingRecipe charcoal).Should().BeTrue("charcoal is made from logs in the furnace");
        charcoal.OutputItemId.Should().Be(Id("charcoal"));
    }

    private static float SmeltSeconds(string input)
    {
        s_table.TryGetByInput(Id(input), out SmeltingRecipe recipe).Should().BeTrue($"{input} is smeltable");
        return recipe.SmeltSeconds;
    }

    private static void Run(ref FurnaceState furnace, int ticks)
    {
        for (int t = 0; t < ticks; t++)
        {
            _ = FurnaceSmelter.Advance(ref furnace, s_table, TickRate);
        }
    }

    private static FurnaceState Loaded(string input, ushort inputCount, string? fuel, ushort fuelCount) => new()
    {
        InputItemId = Id(input),
        InputCount = inputCount,
        FuelItemId = fuel is null ? (ushort)0 : Id(fuel),
        FuelCount = fuelCount,
    };

    private static ushort Id(string code) => (ushort)s_rules.ItemCatalog.ResolveId(code);
}
