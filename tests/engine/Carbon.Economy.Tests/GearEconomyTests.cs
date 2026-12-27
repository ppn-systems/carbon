// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using Carbon.Contracts.Items.Inventory;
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
/// armour set, stats climb with tier, and a tier's kit takes the long grind the owner targets (docs/gameplay/economy.md § 6).
/// </summary>
public sealed class GearEconomyTests(ITestOutputHelper output)
{
    private static readonly EquipmentSlotKind[] s_armourSlots = [EquipmentSlotKind.Head, EquipmentSlotKind.Chest, EquipmentSlotKind.Legs, EquipmentSlotKind.Feet];

    // Dropped resources whose use is not a recipe. Raw ore and crude iron smelt into a metal and gear never takes raw ore;
    // coal is furnace fuel and no recipe takes fuel (ADR-053 ore ladder). Enchant scrolls are spent by the enchanter
    // (ADR-052). Each still has to sell to a trader.
    private static readonly HashSet<string> s_nonRecipeUses =
    [
        "copper_ore", "iron_ore", "crude_iron", "coal",
        "enchant_scroll_minor", "enchant_scroll_greater", "enchant_scroll_ancient", "cleansing_scroll", "reroll_scroll",
    ];

    // 1-gold tier 0 basics: a 30–35 % buy ratio rounds one unit below a coin.
    private static readonly HashSet<string> s_belowOneCoin = ["plant_fiber", "stone_chunk"];

    [Fact]
    public void Loot_EveryDroppedResource_HasTwoRecipeUses()
    {
        SmeltingTable smelting = ShippedConfig.Recipes.Smelting;
        List<string> missing = [];
        // Fish come out of the water, not off a monster (ADR-083), and answer to the same two-recipe rule.
        IEnumerable<ItemCatalogEntry> fish = ShippedConfig.Fishing.Fish.ToArray()
            .Select(f => ShippedConfig.Items.TryGet(f.ItemId, out ItemCatalogEntry? item) ? item : throw new InvalidOperationException($"fish {f.ItemId}"));
        foreach (ItemCatalogEntry item in DroppedResources().Concat(fish))
        {
            if (s_nonRecipeUses.Contains(item.Code))
            {
                bool furnace = smelting.TryGetByInput(item.Id, out _) || smelting.AcceptsAsFuel(item.Id);
                (furnace || item.Tags.Contains("enchanting")).Should().BeTrue($"'{item.Code}' is exempt only as furnace feedstock, fuel or an enchant scroll");
                continue;
            }

            int uses = ShippedConfig.Recipes.All.ToArray().Count(r => r.Ingredients.Any(i => i.ItemId == item.Id));
            if (uses < 2)
            {
                missing.Add($"{item.Code} ({uses})");
            }
        }

        missing.Should().BeEmpty("every dropped material feeds at least two recipes, so surplus drops are never dead weight");
    }

    [Fact]
    public void Loot_EveryDroppedResource_IsSellableToATrader()
    {
        TraderCatalog traders = TraderCatalog.LoadFromJson(ShippedConfig.Read("traders.json"), ShippedConfig.Items, ShippedConfig.Economy);
        PriceBook prices = new(ShippedConfig.Items, ShippedConfig.Economy, ShippedConfig.CraftingFees, traders);
        List<string> unsold = [];
        foreach (ItemCatalogEntry item in DroppedResources())
        {
            TraderProfile? buyer = traders.Profiles.FirstOrDefault(p => p.AcceptsItem(item));
            long unit = buyer is null ? 0 : prices.GetSellPrice(item.Id, buyer);
            if (buyer is null || (unit < 1 && !s_belowOneCoin.Contains(item.Code)))
            {
                unsold.Add($"{item.Code} (buyer={buyer?.Id ?? "none"}, unit={unit})");
            }
        }

        unsold.Should().BeEmpty("every dropped material sells to a village trader for at least one coin a unit");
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

        // Armour: per slot, the best DEF and the best HP never fall from one tier to the next, and the best stat budget
        // rises. MP is the caster sets' own stat (crystal, stormscale), so it is not required of every tier.
        foreach (EquipmentSlotKind slot in s_armourSlots)
        {
            ItemCatalogEntry[] pieces = [.. all.Where(i => i.EquipSlot == slot && i.Category == ItemCategory.Armor)];
            AssertClimbs(pieces, i => i.ArmorDefense, $"{slot} DEF", strictly: false);
            AssertClimbs(pieces, i => i.BonusHealth, $"{slot} HP", strictly: false);
            AssertClimbs(pieces, GearGrindModel.StatBudget, $"{slot} budget", strictly: true);
        }

        // Accessories give distinct small bonuses (one ring HP, the next MP), so only their best budget has to rise.
        AssertClimbs([.. all.Where(i => i.Category == ItemCategory.Accessory)], GearGrindModel.StatBudget, "Accessory budget", strictly: true);

        // Weapons: the hardest hit per family (melee, bow, staff) climbs with every tier that has one.
        foreach (IGrouping<ToolCapabilities, ItemCatalogEntry> family in all.Where(i => i.Category == ItemCategory.Weapon).GroupBy(i => i.Capabilities))
        {
            AssertClimbs([.. family], i => i.BaseDamage, family.Key.ToString(), strictly: true);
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

    private static void AssertClimbs(ItemCatalogEntry[] items, Func<ItemCatalogEntry, double> stat, string family, bool strictly)
    {
        double previous = double.NegativeInfinity;
        int previousTier = 0;
        foreach (IGrouping<int, ItemCatalogEntry> tier in items.Where(i => i.Tier >= 1).GroupBy(i => i.Tier).OrderBy(g => g.Key))
        {
            double best = tier.Max(stat);
            if (strictly)
            {
                best.Should().BeGreaterThan(previous, $"{family}: the best tier {tier.Key} item must beat the best tier {previousTier} item");
            }
            else
            {
                best.Should().BeGreaterThanOrEqualTo(previous, $"{family}: the best tier {tier.Key} item must not fall below the best tier {previousTier} item");
            }

            previous = best;
            previousTier = tier.Key;
        }
    }
}
