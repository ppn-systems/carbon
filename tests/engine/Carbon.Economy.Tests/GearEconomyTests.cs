// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using Carbon.Economy.Loot;
using Carbon.Economy.Trading;
using Carbon.Economy.Vendor;
using Carbon.Items.Definitions;
using Carbon.Items.Smelting;
using FluentAssertions;
using Xunit;
using Xunit.Abstractions;

namespace Carbon.Economy.Tests;

/// <summary>
/// Gear and material economy (prompt #13): every dropped material has uses and a buyer, every tier has a four-piece
/// armour set, stats climb with tier, and a tier's kit takes the long grind the owner targets (docs/economy.md § 9).
/// </summary>
public sealed class GearEconomyTests(ITestOutputHelper output)
{
    private static readonly EquipmentSlotKind[] s_armourSlots = [EquipmentSlotKind.Head, EquipmentSlotKind.Chest, EquipmentSlotKind.Legs, EquipmentSlotKind.Feet];

    [Fact]
    public void Loot_EveryDroppedResource_HasTwoRecipeUses()
    {
        // Smelter feedstock (raw ore and crude iron that smelt into a metal) and furnace fuel follow the ADR-053 ore
        // ladder instead: gear never takes raw ore and no recipe takes fuel, so their use is the furnace. Enchanting
        // scrolls are spent by the enchanter (ADR-052), not by recipes.
        SmeltingTable smelting = ShippedConfig.Recipes.Smelting;
        HashSet<uint> metals = [.. ShippedConfig.Items.All.ToArray().Where(i => i.Tags.Contains("metal")).Select(i => i.Id)];
        HashSet<uint> furnaceOnly = [.. smelting.Recipes.ToArray().Where(r => metals.Contains(r.OutputItemId) && !metals.Contains(r.InputItemId)).Select(r => (uint)r.InputItemId)];
        furnaceOnly.UnionWith(smelting.Fuels.Keys);

        List<string> missing = [];
        foreach (ItemCatalogEntry item in DroppedResources())
        {
            if (furnaceOnly.Contains(item.Id) || item.Tags.Contains("enchanting"))
            {
                continue;
            }

            int uses = ShippedConfig.Recipes.All.ToArray().Count(r => r.Ingredients.Any(i => i.ItemId == item.Id));
            if (uses < 2)
            {
                missing.Add($"{item.Code} ({uses})");
            }
        }

        missing.Should().BeEmpty("every dropped material feeds at least two recipes, so surplus drops are never dead weight");
        furnaceOnly.Should().Contain(ShippedConfig.Items.ResolveId("iron_ore")).And.Contain(ShippedConfig.Items.ResolveId("coal"));
    }

    [Fact]
    public void Loot_EveryDroppedResource_IsSellableToATrader()
    {
        TraderCatalog traders = TraderCatalog.LoadFromJson(ShippedConfig.Read("traders.json"), ShippedConfig.Items, ShippedConfig.Economy);
        PriceBook prices = new(ShippedConfig.Items, ShippedConfig.Economy, traders);
        List<string> unsold = [];
        foreach (ItemCatalogEntry item in DroppedResources())
        {
            TraderProfile? buyer = traders.Profiles.FirstOrDefault(p => p.AcceptsItem(item));
            long unit = buyer is null ? 0 : prices.GetSellPrice(item.Id, buyer);

            // A 1-gold tier 0 basic (plant fibre, stone) rounds below one coin a unit at a 30–35 % buy ratio.
            if (buyer is null || (item.BasePrice >= 3 && unit <= 0))
            {
                unsold.Add($"{item.Code} (buyer={buyer?.Id ?? "none"}, unit={unit})");
            }
        }

        unsold.Should().BeEmpty("every dropped material sells to a village trader at its tier-scaled base price");
    }

    [Fact]
    public void Armor_EveryTier1To6_HasFullFourPieceSet()
    {
        ItemCatalogEntry[] armour = [.. ShippedConfig.Items.All.ToArray().Where(i => i.Category == ItemCategory.Armor)];
        for (int tier = 1; tier <= 6; tier++)
        {
            // A set: one family (the code's first word) that covers head, chest, legs and feet at this tier.
            IEnumerable<string> families = armour.Where(i => i.Tier == tier)
                .GroupBy(i => i.Code.Split('_')[0])
                .Where(g => s_armourSlots.All(slot => g.Any(i => i.EquipSlot == slot)))
                .Select(g => g.Key);
            families.Should().NotBeEmpty($"tier {tier} needs a full four-piece armour set");
        }
    }

    [Fact]
    public void GearStats_IncreaseMonotonicallyByTier()
    {
        ItemCatalogEntry[] all = ShippedConfig.Items.All.ToArray();

        // Armour and accessories: the best stat budget per slot climbs with every tier that has one.
        foreach (EquipmentSlotKind slot in s_armourSlots.Append(EquipmentSlotKind.Accessory1))
        {
            ItemCatalogEntry[] pieces = [.. all.Where(i => i.EquipSlot == slot && i.Category is ItemCategory.Armor or ItemCategory.Accessory)];
            AssertClimbs(pieces, GearGrindModel.StatBudget, slot.ToString());
        }

        // Weapons: the hardest hit per family (melee, bow, staff) climbs with every tier that has one.
        foreach (IGrouping<ToolCapabilities, ItemCatalogEntry> family in all.Where(i => i.Category == ItemCategory.Weapon).GroupBy(i => i.Capabilities))
        {
            AssertClimbs([.. family], i => i.BaseDamage, family.Key.ToString());
        }
    }

    [Theory]
    [InlineData(1)]
    [InlineData(2)]
    [InlineData(3)]
    [InlineData(4)]
    [InlineData(5)]
    [InlineData(6)]
    public void GearCost_HoursToObtain_MeetsGrindTargets(int tier)
    {
        GearGrindModel model = new(tier);
        IReadOnlyList<ItemCatalogEntry> kit = GearGrindModel.Kit(tier);
        GrindCost cost = model.Hours(kit);
        (double min, double max) = GearGrindModel.GrindTargets[tier - 1];

        output.WriteLine(string.Create(CultureInfo.InvariantCulture,
            $"tier {tier} (level {model.FarmLevel}, net {model.NetGoldPerHour:F0} g/h): {cost.TotalHours:F1} h = farming {cost.HoursBySource.Values.Sum():F1} + gold {cost.GoldHours:F1} + furnace {cost.SmeltHours:F1}; gold {cost.Gold:F0}"));
        output.WriteLine("kit: " + string.Join(", ", kit.Select(i => i.Code)));
        foreach ((string source, double hours) in cost.HoursBySource.OrderByDescending(p => p.Value))
        {
            output.WriteLine(string.Create(CultureInfo.InvariantCulture, $"  {source}: {hours:F1} h"));
        }

        cost.TotalHours.Should().BeInRange(min, max, $"a full tier {tier} armour set and weapon is a {min}–{max} hour grind");
        if (tier >= 5)
        {
            cost.NeedsRareDrop.Should().BeTrue($"tier {tier} gear needs rare drops (elite, boss, rare vein or a roll of at most 5 %), not only common materials");
        }
    }

    private static List<ItemCatalogEntry> DroppedResources()
    {
        HashSet<uint> seen = [];
        List<ItemCatalogEntry> resources = [];
        foreach (LootTable table in ShippedConfig.Loot.All)
        {
            foreach (LootEntry entry in table.Guaranteed.ToArray().Concat(table.Weighted.ToArray()))
            {
                if (seen.Add(entry.ItemId) && ShippedConfig.Items.TryGet(entry.ItemId, out ItemCatalogEntry? item) && item.Category == ItemCategory.Resource)
                {
                    resources.Add(item);
                }
            }
        }

        return resources;
    }

    private static void AssertClimbs(ItemCatalogEntry[] items, Func<ItemCatalogEntry, double> stat, string family)
    {
        double previous = double.NegativeInfinity;
        int previousTier = 0;
        foreach (IGrouping<int, ItemCatalogEntry> tier in items.Where(i => i.Tier >= 1).GroupBy(i => i.Tier).OrderBy(g => g.Key))
        {
            double best = tier.Max(stat);
            best.Should().BeGreaterThan(previous, $"{family}: the best tier {tier.Key} item must beat the best tier {previousTier} item");
            previous = best;
            previousTier = tier.Key;
        }
    }
}
