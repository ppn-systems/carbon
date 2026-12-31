// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Collections.Generic;
using System.Linq;
using System.Numerics;
using Carbon.Contracts.Items.Inventory;
using Carbon.Items.Catalog;
using Carbon.Items.Containers;
using Carbon.Items.Crafting;
using Carbon.Items.Definitions;
using Carbon.Maps.Data;
using Carbon.Maps.Props;
using FluentAssertions;
using Xunit;
using Carbon.Items.Catalog.Tools;

namespace Carbon.Items.Tests;

/// <summary>
/// The metal ore ladder (ADR-053): one metal per gear tier, ore veins gated by pickaxe tier, and every metal gear recipe
/// forged from ingots, never from raw ore.
/// </summary>
public sealed class OreLadderTests
{
    private static readonly ItemRules s_rules = ItemRules.LoadShippedDefaults();
    private static readonly PropHarvestTable s_harvest = PropHarvestTable.LoadEmbedded();

    // Vein → its ore, in ladder order (steel is a furnace alloy, gold is the jewellery metal beside the ladder).
    private static readonly (MapPropKind Vein, string Ore)[] s_ladder =
    [
        (MapPropKind.CopperVein, "copper_ore"),
        (MapPropKind.IronVein, "iron_ore"),
        (MapPropKind.SilverVein, "silverthorn_ore"),
        (MapPropKind.EmberiteVein, "emberite_ore"),
        (MapPropKind.StarfallVein, "starfall_ore"),
    ];

    [Fact]
    public void PropHarvest_SilverVein_DropsSilverthornOre()
    {
        ItemSlot drop = PropHarvestDropResolver.ResolveDrop(s_rules, s_harvest, MapPropKind.SilverVein, out uint xp);

        drop.ItemId.Should().Be(s_rules.ItemCatalog.ResolveId("silverthorn_ore"), "silver veins no longer drop iron ore");
        drop.Quantity.Should().BePositive();
        xp.Should().BeGreaterThan(20U, "a tier 3 vein pays more than an iron vein");
    }

    [Fact]
    public void PropHarvest_GoldVein_DropsGoldOre()
    {
        ItemSlot drop = PropHarvestDropResolver.ResolveDrop(s_rules, s_harvest, MapPropKind.GoldVein, out _);
        drop.ItemId.Should().Be(s_rules.ItemCatalog.ResolveId("gold_ore"), "gold veins drop gold ore instead of rough gems");

        uint gem = s_rules.ItemCatalog.ResolveId("rough_gem");
        PropHarvestDropResolver.ResolveBonusDrop(s_rules, s_harvest, MapPropKind.GoldVein, roll: 0.01f).ItemId.Should().Be(gem, "a low roll keeps the rough gem as a bonus");
        PropHarvestDropResolver.ResolveBonusDrop(s_rules, s_harvest, MapPropKind.GoldVein, roll: 0.99f).IsEmpty.Should().BeTrue("most gold veins give no gem");
        PropHarvestDropResolver.ResolveBonusDrop(s_rules, s_harvest, MapPropKind.IronVein, roll: 0f).IsEmpty.Should().BeTrue("only gold veins carry the gem bonus");
    }

    [Fact]
    public void OreLadder_EveryVein_DropsItsOreAndEveryOre_SmeltsToAnIngot()
    {
        foreach ((MapPropKind vein, string ore) in s_ladder)
        {
            PropHarvestDropResolver.ResolveDrop(s_rules, s_harvest, vein, out _).ItemId.Should().Be(s_rules.ItemCatalog.ResolveId(ore), $"{vein} drops {ore}");
            s_rules.RecipeCatalog.Smelting.TryGetByInput(s_rules.ItemCatalog.ResolveId(ore), out _).Should().BeTrue($"{ore} smelts at a furnace");
        }

        s_rules.RecipeCatalog.Smelting.TryGetByInput(s_rules.ItemCatalog.ResolveId("gold_ore"), out _).Should().BeTrue();
    }

    [Fact]
    public void OreLadder_HigherVeins_RequireHigherPickaxeTier()
    {
        byte[] veinTiers = [.. s_ladder.Select(l => Vein(l.Vein).Destructibility.HarvestTier)];
        veinTiers.Should().BeInAscendingOrder("each vein up the ladder needs a better pickaxe").And.OnlyHaveUniqueItems();
        Vein(MapPropKind.GoldVein).Destructibility.HarvestTier.Should().Be(3, "gold sits beside silverthorn");

        byte[] pickaxeTiers = [.. s_rules.Items.All.ToArray()
            .Where(i => i.Category == ItemCategory.Tool && (i.Capabilities & ToolCapabilities.MineMineral) != 0)
            .Select(i => i.HarvestTier)];
        foreach ((MapPropKind vein, string _) in s_ladder)
        {
            byte tier = Vein(vein).Destructibility.HarvestTier;
            pickaxeTiers.Should().Contain(t => t >= tier, $"some pickaxe can mine {vein} (tier {tier})");
        }

        // The pickaxe that mines a vein is forged from the ingots of the vein below it.
        PickaxeTier("crystal_pickaxe").Should().Be(Vein(MapPropKind.SilverVein).Destructibility.HarvestTier);
        PickaxeTier("silverthorn_pickaxe").Should().Be(Vein(MapPropKind.EmberiteVein).Destructibility.HarvestTier);
        PickaxeTier("emberite_pickaxe").Should().Be(Vein(MapPropKind.StarfallVein).Destructibility.HarvestTier);
        PickaxeTier("crystal_pickaxe").Should().BeLessThan(Vein(MapPropKind.EmberiteVein).Destructibility.HarvestTier, "a tier 3 pick cannot mine emberite");
    }

    [Fact]
    public void Recipes_EveryMetalGear_UsesIngotsNotOre()
    {
        HashSet<uint> ingots = Tagged("metal");

        // Raw ore: whatever the furnace smelts into a metal (coal and gems carry the "ore" tag too, but are no metal).
        HashSet<uint> ores = [.. s_rules.RecipeCatalog.Smelting.Recipes.ToArray().Where(r => ingots.Contains(r.OutputItemId) && !ingots.Contains(r.InputItemId)).Select(r => (uint)r.InputItemId)];
        ores.Should().Contain(s_rules.ItemCatalog.ResolveId("iron_ore"));
        List<string> audited = [];
        foreach (CraftingRecipe recipe in s_rules.RecipeCatalog.All)
        {
            ItemCatalogEntry output = Entry(recipe.Output.ItemId);
            bool isGear = output.Category is ItemCategory.Weapon or ItemCategory.Armor or ItemCategory.Tool or ItemCategory.Accessory;
            bool usesMetal = recipe.Ingredients.Any(i => ores.Contains(i.ItemId) || ingots.Contains(i.ItemId));
            if (!isGear || !usesMetal)
            {
                continue;
            }

            audited.Add(recipe.Code);
            recipe.Ingredients.Should().NotContain(i => ores.Contains(i.ItemId), $"'{recipe.Code}' forges metal gear, so it takes ingots, never raw ore");
            recipe.Station.Should().NotBe(CraftingStation.Furnace, "the furnace only smelts");

            if (output.Category != ItemCategory.Accessory && output.Tier >= 1)
            {
                // Metal weapons, armour and tools take the ingot of their own tier (ADR-053 ladder).
                int[] ingotTiers = [.. recipe.Ingredients.Where(i => ingots.Contains(i.ItemId) && Entry(i.ItemId).Code != "iron_nails")
                    .Select(i => Entry(i.ItemId).Tier)];
                ingotTiers.Should().Contain(output.Tier, $"'{recipe.Code}' (tier {output.Tier}) is forged from its tier's ingot");
            }
        }

        audited.Should().Contain(["copper_sword", "iron_sword", "crystal_pickaxe", "orc_war_helm", "ember_blade", "silverthorn_pickaxe"]);
        s_rules.RecipeCatalog.All.ToArray().Where(r => r.Station == CraftingStation.Forge)
            .SelectMany(r => r.Ingredients).Should().NotContain(i => ores.Contains(i.ItemId), "the forge is an anvil now: ore goes to the furnace");
    }

    [Fact]
    public void Recipes_OreToIngot_SmeltOnlyAtTheFurnace()
    {
        foreach (string code in (string[])["copper_ingot", "iron_ingot", "smelt_crude_iron", "steel_ingot", "silverthorn_ingot", "emberite_ingot", "starfall_ingot", "gold_ingot", "charcoal"])
        {
            s_rules.RecipeCatalog.TryGetByCode(code, out CraftingRecipe? recipe).Should().BeTrue(code);
            recipe!.Station.Should().Be(CraftingStation.Furnace, $"'{code}' smelts in a furnace");
        }
    }

    private static MapProp Vein(MapPropKind type) => MapProp.Create(
        type,
        new PropSite((0, 0), new Vector2(16f, 16f)),
        21f,
        isSolid: true,
        default);

    private static byte PickaxeTier(string code) => s_rules.Items.TryGet(s_rules.ItemCatalog.ResolveId(code), out ItemArchetype? pick) ? pick.HarvestTier : (byte)0;

    private static ItemCatalogEntry Entry(uint id) => s_rules.ItemCatalog.TryGet(id, out ItemCatalogEntry? entry) ? entry : throw new InvalidOperationException($"item {id}");

    private static HashSet<uint> Tagged(string tag) =>
        [.. s_rules.ItemCatalog.All.ToArray().Where(i => i.Tags.Contains(tag)).Select(i => i.Id)];
}
