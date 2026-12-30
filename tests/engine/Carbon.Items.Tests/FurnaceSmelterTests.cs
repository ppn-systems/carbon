// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Linq;
using Carbon.Items.Catalog;
using Carbon.Items.Crafting;
using Carbon.Items.Smelting;
using Carbon.Maps.Building.Furnaces;
using FluentAssertions;
using Xunit;

namespace Carbon.Items.Tests;

/// <summary>
/// The furnace smelt rules (ADR-053), stepped one tick at a time against the shipped <c>recipes.json</c>: copper ore
/// smelts 1 → 1 in 5 s on 1 fuel unit, coal burns for 8 units, steel is fuel-only: 2 units in 14 s.
/// </summary>
public sealed class FurnaceSmelterTests
{
    private const ushort TickRate = 30;
    private static readonly ItemRules s_rules = ItemRules.LoadShippedDefaults();
    private static readonly SmeltingTable s_table = s_rules.RecipeCatalog.Smelting;
    private static readonly string[] s_ladder = ["copper_ore", "iron_ore", "silverthorn_ore", "emberite_ore", "starfall_ore"];

    [Fact]
    public void Furnace_SmeltsOneIngotPerSmeltTime_ConsumingFuel()
    {
        FurnaceState furnace = Loaded("copper_ore", 2, "coal", 1);
        int copperTicks = 5 * TickRate;

        for (int t = 1; t < copperTicks; t++)
        {
            FurnaceSmelter.Advance(ref furnace, s_table, TickRate).Should().Be(FurnaceStep.Smelting, $"tick {t} is inside the first 5 s smelt");
        }

        furnace.FuelCount.Should().Be(0, "the first smelt burned the only coal");
        furnace.FuelCharge.Should().Be(8, "one coal burns for 8 smelts, spent when the smelt completes");
        furnace.OutputCount.Should().Be(0);

        FurnaceSmelter.Advance(ref furnace, s_table, TickRate).Should().Be(FurnaceStep.Produced);
        furnace.OutputItemId.Should().Be(Id("copper_ingot"));
        furnace.OutputCount.Should().Be(1);
        furnace.InputCount.Should().Be(1, "one ingot takes one ore");
        furnace.FuelCharge.Should().Be(7, "one smelt of the coal's charge is spent");

        Run(ref furnace, copperTicks);
        furnace.OutputCount.Should().Be(2);
        furnace.InputCount.Should().Be(0);
        furnace.InputItemId.Should().Be(0);
        furnace.FuelCharge.Should().Be(6, "two smelts spent; the rest of the coal stays burning for the next load");
    }

    [Fact]
    public void Furnace_Steel_BurnsTwoFuelUnitsAndTakesNoCoalAsIngredient()
    {
        FurnaceState furnace = Loaded("iron_ingot", 1, "coal", 2);

        Run(ref furnace, 14 * TickRate);

        furnace.OutputItemId.Should().Be(Id("steel_ingot"));
        furnace.OutputCount.Should().Be(1);
        furnace.FuelCount.Should().Be(1, "coal is only fuel: one burned, the other stays in the fuel slot");
        furnace.FuelCharge.Should().Be(6, "steel burns two of the coal's eight units");

        // Any fuel smelts steel: four planks cover two steel ingots' fuel.
        FurnaceState planks = Loaded("iron_ingot", 2, "wood_plank", 4);
        Run(ref planks, 2 * 14 * TickRate);
        planks.OutputCount.Should().Be(2);
        planks.FuelCount.Should().Be(0);
    }

    [Fact]
    public void Furnace_StopsWhenFuelOrInputRunsOut()
    {
        // Fuel runs out: one plank (1 smelt) for two ore (2 smelts).
        FurnaceState starved = Loaded("copper_ore", 2, "wood_plank", 1);
        Run(ref starved, 5 * TickRate);
        starved.OutputCount.Should().Be(1);
        FurnaceSmelter.Advance(ref starved, s_table, TickRate).Should().Be(FurnaceStep.NoFuel);
        starved.IsSmelting.Should().BeFalse();
        starved.InputCount.Should().Be(1, "the ore that could not be smelted stays in the furnace");
        FurnaceSmelter.CanProgress(in starved, s_table).Should().BeFalse();

        // Input runs out: plenty of coal, one ingot's worth of ore.
        FurnaceState emptied = Loaded("iron_ore", 1, "coal", 3);
        Run(ref emptied, 8 * TickRate);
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
        FurnaceState furnace = Loaded("copper_ore", 2, "coal", 1);
        furnace.OutputItemId = Id("copper_ingot");
        furnace.OutputCount = 99;

        for (int t = 0; t < 10 * TickRate; t++)
        {
            FurnaceSmelter.Advance(ref furnace, s_table, TickRate).Should().Be(FurnaceStep.OutputBlocked);
        }

        furnace.OutputCount.Should().Be(99, "the output never overflows its stack");
        furnace.InputCount.Should().Be(2, "no ore is spent while paused");
        furnace.FuelCount.Should().Be(1, "no fuel is burned while paused");

        furnace.OutputCount = 0; // the player takes the ingots
        furnace.OutputItemId = 0;
        Run(ref furnace, 5 * TickRate);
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
        FurnaceState furnace = Loaded("copper_ore", 1, "coal", 1);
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
    public void Furnace_HigherTierOre_ConsumesMoreFuelPerIngot()
    {
        // Fuel units per ingot climb with the ore's tier (recipes.json → fuelSmelts).
        int[] spent = [.. s_ladder.Select(ore =>
        {
            FurnaceState furnace = Loaded(ore, 1, "coal", 1);
            RunUntilProduced(ref furnace);
            return 8 - furnace.FuelCharge;
        })];
        spent.Should().Equal([1, 1, 2, 3, 4], "copper and iron burn 1 unit, silverthorn 2, emberite 3, starfall 4");

        // So one coal (8 units) smelts eight copper ingots but only two starfall ingots.
        FurnaceState copper = Loaded("copper_ore", 10, "coal", 1);
        Run(ref copper, 12 * 5 * TickRate);
        copper.OutputCount.Should().Be(8);

        FurnaceState starfall = Loaded("starfall_ore", 3, "coal", 1);
        Run(ref starfall, 3 * 32 * TickRate);
        starfall.OutputCount.Should().Be(2);
        FurnaceSmelter.Advance(ref starfall, s_table, TickRate).Should().Be(FurnaceStep.NoFuel, "the coal is spent after two starfall ingots");
    }

    [Fact]
    public void Furnace_HigherTierOre_TakesLonger()
    {
        int[] ticks = [.. s_ladder.Select(ore =>
        {
            FurnaceState furnace = Loaded(ore, 1, "coal", 1);
            return RunUntilProduced(ref furnace);
        })];
        ticks.Should().BeInAscendingOrder().And.OnlyHaveUniqueItems("each ore up the ladder takes longer per ingot");
        ticks.Should().Equal([5 * TickRate, 8 * TickRate, 18 * TickRate, 24 * TickRate, 32 * TickRate]);
    }

    [Fact]
    public void SmeltingTable_ShippedRecipes_FollowTheLadderTimes()
    {
        SmeltSeconds("iron_ingot").Should().Be(14f, "steel is smelted from an iron ingot in 14 s");
        s_table.TryGetByInput(Id("iron_ingot"), out SmeltingRecipe steel).Should().BeTrue();
        steel.FuelSmelts.Should().Be(2);
        SmeltSeconds("gold_ore").Should().Be(12f);

        s_table.FuelSmeltsOf(Id("wood_log")).Should().Be(2);
        s_table.FuelSmeltsOf(Id("wood_plank")).Should().Be(1);
        s_table.FuelSmeltsOf(Id("coal")).Should().Be(8);
        s_table.FuelSmeltsOf(Id("charcoal")).Should().Be(6);
        s_table.TryGetByInput(Id("wood_log"), out SmeltingRecipe charcoal).Should().BeTrue("charcoal is made from logs in the furnace");
        charcoal.OutputItemId.Should().Be(Id("charcoal"));
    }

    private static int RunUntilProduced(ref FurnaceState furnace)
    {
        for (int t = 1; t <= 3600 * TickRate; t++)
        {
            if (FurnaceSmelter.Advance(ref furnace, s_table, TickRate) == FurnaceStep.Produced)
            {
                return t;
            }
        }

        throw new InvalidOperationException("the furnace never produced");
    }

    [Theory]
    [InlineData("copper_ore", 3, "coal", 1)]
    [InlineData("copper_ore", 200, "coal", 10)]
    [InlineData("copper_ore", 4, "wood_plank", 2)]
    [InlineData("iron_ingot", 30, "coal", 3)]
    [InlineData("copper_ore", 2, null, 0)]
    public void Pass_LeavesTheFurnaceAsThatManyTicksWould(string input, int inputs, string? fuel, int fuels)
    {
        foreach (int ticks in new[] { 1, 149, 150, 151, 4_500, 8_250, 11 * 25 * TickRate })
        {
            FurnaceState passed = Loaded(input, (ushort)inputs, fuel, (ushort)fuels);
            // A smelt under way when the night begins.
            Run(ref passed, 37);
            FurnaceState ticked = passed;

            FurnaceSmelter.Pass(ref passed, s_table, TickRate, ticks);
            for (int t = 0; t < ticks; t++)
            {
                if (FurnaceSmelter.Advance(ref ticked, s_table, TickRate) is not (FurnaceStep.Smelting or FurnaceStep.Produced))
                {
                    break;
                }
            }

            passed.Should().Be(ticked, $"{ticks} ticks passed at once");
        }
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
