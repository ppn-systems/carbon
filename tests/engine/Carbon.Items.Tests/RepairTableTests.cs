// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.IO;
using Carbon.Contracts.Common;
using Carbon.Items.Catalog;
using Carbon.Items.Containers;
using Carbon.Items.Crafting;
using Carbon.Items.Repair;
using FluentAssertions;
using Xunit;

namespace Carbon.Items.Tests;

/// <summary>
/// The shipped <c>repair.json</c> (ADR-028): material families by item material and tier, step quotes, the blacksmith
/// fee and validation. Expected values are worked out by hand from the shipped numbers, not with the formula.
/// </summary>
public sealed class RepairTableTests
{
    private static readonly ItemRules s_rules = ItemRules.LoadShippedDefaults();
    private static readonly string s_shippedJson = ItemRules.ReadShippedDocument("repair.json");

    private static RepairTable Table => s_rules.Repair;

    private static uint Id(string code) => s_rules.ItemCatalog.ResolveId(code);

    private static ItemSlot Item(string code, float durability, byte level = 0) => new(Id(code), 1, InstanceId: 7, Durability: durability, UpgradeLevel: level);

    [Theory]
    [InlineData("wood_axe", "wood_log", "plant_fiber")]
    [InlineData("stone_pickaxe", "stone_chunk", "plant_fiber")]
    [InlineData("iron_sword", "iron_ingot", null)]
    [InlineData("iron_chestplate", "iron_ingot", null)]
    [InlineData("leather_tunic", "leather", null)]
    [InlineData("crystal_pickaxe", "mana_crystal", null)]
    public void TryQuoteFull_ShippedFamilies_UseTheItemsOwnMaterial(string item, string first, string? second)
    {
        Table.TryQuoteFull(Item(item, 1f), RepairVenue.Station, out RepairQuote quote).Should().Be(RepairError.None);

        quote.MaterialCount.Should().Be(second is null ? 1 : 2);
        quote.GetMaterial(0).ItemId.Should().Be(Id(first));
        if (second is not null)
        {
            quote.GetMaterial(1).ItemId.Should().Be(Id(second));
        }
    }

    [Fact]
    public void TryQuote_HalfWornIronSwordAtTheBlacksmith_FullAndPartialPinnedValues()
    {
        // Iron sword: 200 max, tier 2 (150 %), uncommon, 110 base gold; iron family = 2 ingots per full repair.
        ItemSlot sword = Item("iron_sword", 100f);

        Table.TryQuote(sword, 5, RepairVenue.Blacksmith, out RepairQuote full).Should().Be(RepairError.None);
        full.StepsNeeded.Should().Be(5, "100 of 200 missing in 10 % steps");
        full.IsFull.Should().BeTrue();
        full.NewDurability.Should().Be(200f);
        full.GetMaterial(0).Should().Be(new RecipeIngredient(Id("iron_ingot"), 2));
        full.GoldFee.Should().Be(17);
        full.RequiredStationTier.Should().Be(2);

        Table.TryQuote(sword, 2, RepairVenue.Blacksmith, out RepairQuote partial).Should().Be(RepairError.None);
        partial.IsFull.Should().BeFalse();
        partial.RestoredDurability.Should().Be(40f);
        partial.NewDurability.Should().Be(140f);
        partial.GetMaterial(0).Quantity.Should().Be(1);
        partial.GoldFee.Should().Be(7);
    }

    [Fact]
    public void TryQuote_AtAPlayerStation_ChargesNoGold()
    {
        Table.TryQuote(Item("iron_sword", 100f), 5, RepairVenue.Station, out RepairQuote quote).Should().Be(RepairError.None);

        quote.GoldFee.Should().Be(0);
        quote.GetMaterial(0).Quantity.Should().Be(2, "materials do not depend on the venue");
    }

    [Fact]
    public void TryQuoteFull_NearlyBrokenWoodAxe_TakesTwoLogsAndTwoFibres()
    {
        Table.TryQuoteFull(Item("wood_axe", 1f), RepairVenue.Blacksmith, out RepairQuote quote).Should().Be(RepairError.None);

        quote.StepsNeeded.Should().Be(10);
        quote.GetMaterial(0).Should().Be(new RecipeIngredient(Id("wood_log"), 2));
        quote.GetMaterial(1).Should().Be(new RecipeIngredient(Id("plant_fiber"), 2));
        quote.GoldFee.Should().Be(2, "common items pay half the fee: 30 % of 12 gold, halved, rounded up");
        quote.RequiredStationTier.Should().Be(1, "a workbench is enough for wood");
    }

    [Fact]
    public void TryQuoteFull_HigherTierCrystalPick_ScalesMaterialsAndNeedsTheBlacksmith()
    {
        // Crystal pickaxe: 250 max, tier 3 (200 %), rare (175 %), 170 base; half worn = 5 steps.
        Table.TryQuoteFull(Item("crystal_pickaxe", 125f), RepairVenue.Blacksmith, out RepairQuote quote).Should().Be(RepairError.None);

        quote.StepsNeeded.Should().Be(5);
        quote.GetMaterial(0).Should().Be(new RecipeIngredient(Id("mana_crystal"), 2));
        quote.GoldFee.Should().Be(45);
        quote.RequiredStationTier.Should().Be(Table.BlacksmithTier);
    }

    [Fact]
    public void TryQuoteFull_EnhancedSword_RepairsToTheEnhancedMaximum()
    {
        // +5 iron sword: 200 × 1.25 = 250 max (enhancement.json durability curve); at 150 it is 40 % worn (4 steps).
        Table.TryQuoteFull(Item("iron_sword", 150f, level: 5), RepairVenue.Station, out RepairQuote quote).Should().Be(RepairError.None);

        quote.MaxDurability.Should().Be(250f);
        quote.StepsNeeded.Should().Be(4);
        quote.NewDurability.Should().Be(250f);
    }

    [Fact]
    public void TryQuote_InvalidRequests_AreRefusedWithTheirReason()
    {
        Table.TryQuote(Item("iron_sword", 200f), 1, RepairVenue.Station, out _).Should().Be(RepairError.NotDamaged);
        Table.TryQuote(new ItemSlot(Id("wood_log"), 5), 1, RepairVenue.Station, out _).Should().Be(RepairError.NotRepairable);
        Table.TryQuote(Item("iron_sword", 0f), 1, RepairVenue.Station, out _).Should().Be(RepairError.NotRepairable, "ADR-035: an item at 0 durability no longer exists and cannot be repaired back");
        Table.TryQuote(ItemSlot.Empty, 1, RepairVenue.Station, out _).Should().Be(RepairError.EmptySlot);
        Table.TryQuote(Item("iron_sword", 100f), 6, RepairVenue.Station, out _).Should().Be(RepairError.TooManySteps);
        Table.TryQuote(Item("iron_sword", 100f), 0, RepairVenue.Station, out _).Should().Be(RepairError.InvalidRequest);
        Table.TryQuote(Item("iron_sword", 100f), 1, RepairVenue.None, out _).Should().Be(RepairError.InvalidRequest);
    }

    [Theory]
    [InlineData(RepairVenue.Station)]
    [InlineData(RepairVenue.Blacksmith)]
    public void TryQuote_HalfFullWateringCan_IsNotRepairable(RepairVenue venue) =>
        // Its durability is its water: a repair would sell water for wood or gold (ADR-028).
        Table.TryQuote(Item("watering_can", 10f), 1, venue, out _).Should().Be(RepairError.NotRepairable);

    [Theory]
    [InlineData("\"notRepairable\": [ \"watering_can\" ]", "\"notRepairable\": [ \"watering_can\", \"iron_sword\" ]", "iron_sword")]
    [InlineData("\"notRepairable\": [ \"watering_can\" ]", "\"notRepairable\": [ ]", "watering_can")]
    public void LoadFromJson_ItemInBothListsOrInNone_IsRejectedByName(string find, string replace, string code)
    {
        ArgumentNullException.ThrowIfNull(find);
        s_shippedJson.Should().Contain(find);

        Action load = () => RepairTable.LoadFromJson(s_shippedJson.Replace(find, replace, StringComparison.Ordinal), s_rules.ItemCatalog, s_rules.Enhancement);

        load.Should().Throw<InvalidDataException>().WithMessage($"*'{code}'*");
    }

    [Fact]
    public void GetAffordableSteps_ShortOfIngots_IsTheLargestStepCountTheBagPaysFor()
    {
        ItemSlot[] bag = [new ItemSlot(Id("iron_ingot"), 1), ItemSlot.Empty];

        Table.GetAffordableSteps(Item("iron_sword", 1f), RepairVenue.Station, bag, gold: 0)
            .Should().Be(3, "one ingot covers up to 3 steps (3 × 10 % × 2 × 150 % = 0.9 ingots)");
    }

    [Fact]
    public void GetAffordableSteps_AtTheBlacksmithShortOfGold_StopsAtTheFeeThePlayerCanPay()
    {
        // Enough ingots for a full repair of a half-worn sword (5 steps, 17 g), but only 7 gold: 2 steps cost 7 g.
        ItemSlot[] bag = [new ItemSlot(Id("iron_ingot"), 9)];

        Table.GetAffordableSteps(Item("iron_sword", 100f), RepairVenue.Blacksmith, bag, gold: 7).Should().Be(2);
        Table.GetAffordableSteps(Item("iron_sword", 100f), RepairVenue.Station, bag, gold: 0).Should().Be(5, "a station charges no fee");
    }

    [Fact]
    public void LoadShippedDefaults_EveryItemWithDurabilityButTheWateringCan_HasAFamily()
    {
        foreach (Definitions.ItemCatalogEntry item in s_rules.ItemCatalog.All)
        {
            bool repairable = item.MaxDurability > 0f && item.Code != "watering_can";
            Table.TryGetFamily(item.Id, out RepairFamily? family).Should().Be(repairable, item.Code);
            if (repairable)
            {
                family!.Materials.Length.Should().BePositive(item.Code);
            }
        }
    }

    [Fact]
    public void LoadShippedDefaults_ItemStatingAMaterial_IsRepairedWithThatMaterialFamily()
    {
        int stated = 0;
        foreach (Definitions.ItemCatalogEntry item in s_rules.ItemCatalog.All)
        {
            if (item.Material == Definitions.ItemMaterial.None)
            {
                continue;
            }

            stated++;
            Table.TryGetFamily(item.Id, out RepairFamily? family).Should().BeTrue(item.Code);
            family!.Id.Should().Be(item.Material.ToString().ToLowerInvariant(), $"items.json says '{item.Code}' is {item.Material}");
        }

        stated.Should().BePositive("the wood and stone tools state their material");
    }

    [Theory]
    [InlineData("\"item\": \"iron_ingot\", \"qty\": 2 } ],\n      \"items\": [ \"iron_sword\"", "\"item\": \"no_such_item\", \"qty\": 2 } ],\n      \"items\": [ \"iron_sword\"", "materials must exist in items.json")]
    [InlineData(", \"orc_war_helm\" ]", " ]", "every item with durability needs a family")]
    [InlineData("\"items\": [ \"bone_bow\" ]", "\"items\": [ \"bone_bow\", \"iron_sword\" ]", "an item belongs to one family")]
    [InlineData("\"stepPercent\": 10", "\"stepPercent\": 7", "steps must divide a full repair")]
    [InlineData("\"stationReachTiles\": 5", "\"stationReachTiles\": 0", "a station must be reachable")]
    [InlineData("\"criticalPercent\": 10", "\"criticalPercent\": 25", "the critical share must be below the low share")]
    [InlineData("\"criticalPercent\": 10", "\"criticalPercent\": 0", "a break needs a warning share above 0")]
    [InlineData("{ \"item\": \"leather\", \"qty\": 2 }", "{ \"item\": \"iron_sword\", \"qty\": 2 }", "a material cannot itself have durability")]
    [InlineData("\"stationTier\": 3,\n      \"materials\": [ { \"item\": \"mana_crystal\"", "\"stationTier\": 4,\n      \"materials\": [ { \"item\": \"mana_crystal\"", "a family needs a tier some station provides")]
    [InlineData("\"weaponStrikeWearByTier\": [1.5, 0.3, 0.12, 0.05, 0.05, 0.01, 0.01]", "\"weaponStrikeWearByTier\": [1.5, 0, 0.12, 0.05, 0.05, 0.01, 0.01]", "weapon strike wear must be positive")]
    [InlineData("\"toolCombatStrikeWear\": 2.2", "\"toolCombatStrikeWear\": 0", "tool combat strike wear must be positive")]
    public void LoadFromJson_InvalidDocument_IsRejected(string find, string replace, string because)
    {
        ArgumentNullException.ThrowIfNull(find);
        s_shippedJson.Should().Contain(find);
        int at = s_shippedJson.IndexOf(find, StringComparison.Ordinal);
        string broken = string.Concat(s_shippedJson.AsSpan(0, at), replace, s_shippedJson.AsSpan(at + find.Length));

        Action load = () => RepairTable.LoadFromJson(broken, s_rules.ItemCatalog, s_rules.Enhancement);

        load.Should().Throw<InvalidDataException>(because);
    }

    [Theory]
    [InlineData(200f, 200f, DurabilityBand.Healthy)]
    [InlineData(50.1f, 200f, DurabilityBand.Healthy)]
    [InlineData(50f, 200f, DurabilityBand.Low)]
    [InlineData(20.1f, 200f, DurabilityBand.Low)]
    [InlineData(20f, 200f, DurabilityBand.Critical)]
    [InlineData(1f, 200f, DurabilityBand.Critical)]
    [InlineData(0f, 0f, DurabilityBand.Healthy)]
    public void GetDurabilityBand_ShippedShares_SplitAt25And10Percent(float durability, float max, DurabilityBand expected)
    {
        Table.WarningLowPercent.Should().Be(25);
        Table.WarningCriticalPercent.Should().Be(10);

        Table.GetDurabilityBand(durability, max).Should().Be(expected, "repair.json → durabilityWarning is 25 % / 10 % (ADR-035)");
    }

    [Fact]
    public void GetCombatStrikeWear_ShippedTable_ScalesByWeaponTierAndClampsTools()
    {
        Table.GetCombatStrikeWear(Definitions.ItemCategory.Weapon, 0).Should().BeApproximately(1.5f, 1e-6f);
        Table.GetCombatStrikeWear(Definitions.ItemCategory.Weapon, 1).Should().BeApproximately(0.3f, 1e-6f);
        Table.GetCombatStrikeWear(Definitions.ItemCategory.Weapon, 2).Should().BeApproximately(0.12f, 1e-6f);
        Table.GetCombatStrikeWear(Definitions.ItemCategory.Weapon, 3).Should().BeApproximately(0.05f, 1e-6f);
        Table.GetCombatStrikeWear(Definitions.ItemCategory.Weapon, 4).Should().BeApproximately(0.05f, 1e-6f);
        Table.GetCombatStrikeWear(Definitions.ItemCategory.Weapon, 5).Should().BeApproximately(0.01f, 1e-6f);
        Table.GetCombatStrikeWear(Definitions.ItemCategory.Weapon, 6).Should().BeApproximately(0.01f, 1e-6f);
        Table.GetCombatStrikeWear(Definitions.ItemCategory.Weapon, 99).Should().BeApproximately(0.01f, 1e-6f, "tiers above the table clamp to the highest defined tier");
        Table.GetCombatStrikeWear(Definitions.ItemCategory.Tool, 3).Should().BeApproximately(2.2f, 1e-6f);
    }
}
