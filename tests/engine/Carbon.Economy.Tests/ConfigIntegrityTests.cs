// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text.Json;
using Carbon.Contracts.Items.Inventory;
using Carbon.Economy.Config;
using Carbon.Economy.Loot;
using Carbon.Economy.Serialization;
using Carbon.Economy.Trading;
using Carbon.Economy.Vendor;
using Carbon.Items.Catalog;
using Carbon.Items.Containers;
using Carbon.Items.Crafting;
using Carbon.Items.Definitions;
using Carbon.Items.LuckyWheel;
using Carbon.Items.Serialization;
using FluentAssertions;
using Xunit;
using Carbon.Economy.Config.Modeling;

namespace Carbon.Economy.Tests;

/// <summary>
/// Guards the shipped JSON configs: any edit that breaks references, themes or the price model fails CI.
/// </summary>
public sealed class ConfigIntegrityTests
{
    [Fact]
    public void ShippedConfigs_Load_WithoutValidationErrors()
    {
        ShippedConfig.Items.Count.Should().BeGreaterThan(50);
        ShippedConfig.Recipes.Count.Should().BeGreaterThan(40);
        ShippedConfig.Loot.All.Length.Should().BeGreaterThanOrEqualTo(5);
        ShippedConfig.Economy.MaxLevel.Should().Be(100);
    }

    [Fact]
    public void Recipes_EveryIngredientAndOutput_ReferencesExistingItem()
    {
        RecipeCatalogDocument document = JsonSerializer.Deserialize(ShippedConfig.Read("recipes.json"), ItemsJsonContext.Default.RecipeCatalogDocument)!;

        foreach (RecipeDefinition recipe in document.Recipes)
        {
            foreach (RecipeItemAmount amount in recipe.Ingredients.Concat(recipe.Outputs))
            {
                ShippedConfig.Items.TryGetByCode(amount.Item, out _).Should().BeTrue($"recipe '{recipe.Code}' references '{amount.Item}'");
            }
        }
    }

    [Fact]
    public void LootTables_EveryEntry_ReferencesExistingItem()
    {
        LootTableDocument document = JsonSerializer.Deserialize(ShippedConfig.Read("loot.json"), EconomyJsonContext.Default.LootTableDocument)!;

        foreach (LootTableDefinition table in document.Tables)
        {
            foreach (LootEntryDefinition entry in table.Guaranteed.Concat(table.Entries))
            {
                ShippedConfig.Items.TryGetByCode(entry.Item, out _).Should().BeTrue($"loot table '{table.Id}' references '{entry.Item}'");
            }
        }
    }

    [Theory]
    [InlineData("slime")]
    [InlineData("orc")]
    [InlineData("demon")]
    [InlineData("blood_monster")]
    [InlineData("skeleton")]
    [InlineData("golem")]
    [InlineData("wolf")]
    [InlineData("wraith")]
    [InlineData("slime_king")]
    [InlineData("orc_warlord")]
    public void LootTables_ExistForEveryMonsterFamily(string monsterId)
    {
        ShippedConfig.Loot.TryGet(monsterId, out LootTable? table).Should().BeTrue($"monster '{monsterId}' needs a loot table");
        table!.Kind.Should().Be(LootSourceKind.Monster);
    }

    [Fact]
    public void LootTables_OnlyContainThemedOrGenericItems()
    {
        foreach (LootTable table in ShippedConfig.Loot.All)
        {
            // The reward of a won defence battle (ADR-096) is a war chest of building materials, not a monster family's drop.
            // So is the old chest of a freed outpost (ADR-205 D9).
            if (table.Kind is LootSourceKind.Defence or LootSourceKind.Chest)
            {
                continue;
            }

            foreach (LootEntry entry in table.Guaranteed.ToArray().Concat(table.Weighted.ToArray()))
            {
                ItemCatalogEntry item = Item(entry.ItemId);
                item.Tags.Should().Contain(
                    tag => tag == table.Theme || tag == LootCatalog.GenericTag,
                    $"'{table.Id}' may only drop '{table.Theme}'-themed or generic items, but lists '{item.Code}'");
            }
        }
    }

    [Fact]
    public void ItemsJson_SharedIds_MatchStarterGameCatalog()
    {
        foreach (ItemArchetype archetype in ItemRules.LoadShippedDefaults().Items.All)
        {
            ShippedConfig.Items.TryGet(archetype.Id, out ItemCatalogEntry? item).Should().BeTrue($"items.json must define starter item {archetype.Id}");
            item!.Code.Should().Be(archetype.Code);
            item.Category.Should().Be(archetype.Category, $"'{archetype.Code}' category");
            item.MaxStack.Should().Be(archetype.MaxStackSize, $"'{archetype.Code}' stack size");
            item.MaxDurability.Should().Be(archetype.MaxDurability, $"'{archetype.Code}' durability");
        }
    }

    [Fact]
    public void Food_SurvivalFoodIds_AreTaggedConsumables()
    {
        // food.json (survival) owns nutrition and references these ids; items.json only tags them.
        string[] foodIds = ["berries", "raw_meat", "cooked_meat", "bread", "stew", "slime_jelly", "roast_meat", "arcane_pie"];
        foreach (string code in foodIds)
        {
            ShippedConfig.Items.TryGetByCode(code, out ItemCatalogEntry? item).Should().BeTrue($"food item '{code}' must exist");
            item!.Category.Should().Be(ItemCategory.Consumable, $"'{code}' is food");
            item.Tags.Should().Contain("food");
        }
    }

    [Fact]
    public void Monsters_EveryLootTableId_ExistsInLootJson()
    {
        using JsonDocument monsters = JsonDocument.Parse(ShippedConfig.Read("monsters.json"));
        foreach (JsonElement monster in monsters.RootElement.GetProperty("monsters").EnumerateArray())
        {
            string lootTableId = monster.GetProperty("lootTableId").GetString()!;
            ShippedConfig.Loot.TryGet(lootTableId, out LootTable? table).Should().BeTrue($"monster '{monster.GetProperty("id").GetString()}' references loot table '{lootTableId}'");
            bool isElite = monster.TryGetProperty("isElite", out JsonElement elite) && elite.GetBoolean();
            table!.IsElite.Should().Be(isElite, $"loot table '{lootTableId}' elite flag must match monsters.json");
            bool isBoss = monster.TryGetProperty("isBoss", out JsonElement boss) && boss.GetBoolean();
            table.IsBoss.Should().Be(isBoss, $"loot table '{lootTableId}' boss flag must match monsters.json");
        }
    }

    [Fact]
    public void Items_ThatWearOut_HavePriceForRepair()
    {
        foreach (ItemCatalogEntry item in ShippedConfig.Items.All)
        {
            if (item.MaxDurability > 0f)
            {
                item.BasePrice.Should().BePositive($"'{item.Code}' needs a base price so repair is a real sink");
            }
        }
    }

    [Fact]
    public void Recipes_NeverDestroyBaseValue()
    {
        PriceBook prices = new(ShippedConfig.Items, ShippedConfig.Economy, ShippedConfig.CraftingFees);
        foreach (CraftingRecipe recipe in ShippedConfig.Recipes.All)
        {
            prices.GetOutputValue(recipe).Should().BeGreaterThanOrEqualTo(
                recipe.Ingredients.Sum(i => ShippedConfig.Items.TryGet(i.ItemId, out ItemCatalogEntry? item) ? item.BasePrice * i.Quantity : 0L),
                $"crafting '{recipe.Code}' should add value at base prices");
        }
    }

    [Fact]
    public void Vendor_BuyCraftSellLoops_NeverMintGold()
    {
        PriceBook prices = new(ShippedConfig.Items, ShippedConfig.Economy, ShippedConfig.CraftingFees);
        foreach (ItemCatalogEntry item in ShippedConfig.Items.All)
        {
            long buy = prices.GetBuyPrice(item.Id);
            if (buy >= 0)
            {
                prices.GetSellPrice(item.Id).Should().BeLessThan(Math.Max(1, buy), $"'{item.Code}' sells for less than it costs");
            }
        }

        foreach (CraftingRecipe recipe in ShippedConfig.Recipes.All)
        {
            long cost = prices.GetCraftingFee(recipe);
            bool allBuyable = true;
            foreach (RecipeIngredient ingredient in recipe.Ingredients)
            {
                long unit = prices.GetBuyPrice(ingredient.ItemId);
                allBuyable &= unit >= 0;
                cost += Math.Max(0, unit) * ingredient.Quantity;
            }

            if (!allBuyable)
            {
                continue;
            }

            long resale = 0;
            for (int i = 0; i < recipe.OutputCount; i++)
            {
                ItemSlot output = recipe.GetOutput(i);
                resale += prices.GetSellPrice(output.ItemId) * output.Quantity;
            }

            resale.Should().BeLessThan(Math.Max(1, cost), $"buying ingredients for '{recipe.Code}' and selling the result must lose gold");
        }
    }

    [Fact]
    public void ItemCatalog_WithUnknownProperty_FailsLoudly()
    {
        const string json = """{ "version": 1, "items": [ { "id": 1, "code": "x", "basePrise": 5 } ] }""";
        Action act = () => ItemCatalog.LoadFromJson(json);
        act.Should().Throw<InvalidDataException>().WithMessage("*basePrise*");
    }

    [Fact]
    public void Loaders_WithOmittedOptionalFields_KeepDocumentedDefaults()
    {
        ItemCatalog items = ItemCatalog.LoadFromJson("""{ "version": 1, "items": [ { "id": 1, "code": "x" } ] }""");
        items.TryGet(1, out ItemCatalogEntry? item).Should().BeTrue();
        item!.MaxStack.Should().Be(99);
        item.Tags.Should().BeEmpty();

        LootCatalog loot = LootCatalog.LoadFromJson(
            """{ "version": 1, "tables": [ { "id": "slime", "minLevel": 1, "maxLevel": 5, "entries": [ { "item": "slime_gel" } ] } ] }""",
            ShippedConfig.Items,
            ShippedConfig.Economy);
        loot.TryGet("slime", out LootTable? table).Should().BeTrue();
        table!.Rolls.Should().Be(1);
        table.EliteExtraRolls.Should().Be(1);
        table.BossExtraRolls.Should().Be(3);
        table.Weighted[0].Weight.Should().Be(1);
    }

    [Fact]
    public void RecipeCatalog_WithUnknownItem_FailsLoudly()
    {
        const string json = """
            { "version": 1, "recipes": [ { "id": 1, "code": "r", "ingredients": [ { "item": "wood_log", "qty": 1 } ], "outputs": [ { "item": "unobtainium", "qty": 1 } ] } ] }
            """;
        Action act = () => RecipeCatalog.LoadFromJson(json, ShippedConfig.Items);
        act.Should().Throw<InvalidDataException>().WithMessage("*unobtainium*");
    }

    [Fact]
    public void LootCatalog_WithUnknownItem_FailsLoudly()
    {
        const string json = """
            { "version": 1, "tables": [ { "id": "slime", "minLevel": 1, "maxLevel": 5, "entries": [ { "item": "slime_gell", "weight": 1 } ] } ] }
            """;
        Action act = () => LootCatalog.LoadFromJson(json, ShippedConfig.Items, ShippedConfig.Economy);
        act.Should().Throw<InvalidDataException>().WithMessage("*slime_gell*");
    }

    [Fact]
    public void EconomyConfig_WithSellAboveBuy_FailsValidation()
    {
        EconomyConfig config = ShippedConfig.Economy with { Vendor = new VendorConfig { BuyMarkupPercent = 100, SellRatioPercent = 100 } };
        Action act = config.Validate;
        act.Should().Throw<InvalidDataException>().WithMessage("*sellRatioPercent*");
    }

    [Theory]
    [InlineData(10, 20, 90, "percent >= 100")]
    [InlineData(10, 20, 150, "must not overlap")]
    public void EconomyConfig_WithBadConsumablePriceBands_FailsValidation(int minLevel, int maxLevel, int percent, string message)
    {
        // The shipped bands already cover 1-100, so any extra band overlaps; a band below 100% fails first.
        List<PriceBand> bands = [.. ShippedConfig.Economy.Vendor.ConsumablePriceBands, new PriceBand { MinLevel = minLevel, MaxLevel = maxLevel, Percent = percent }];
        EconomyConfig config = ShippedConfig.Economy with { Vendor = ShippedConfig.Economy.Vendor with { ConsumablePriceBands = bands } };

        Action act = config.Validate;

        act.Should().Throw<InvalidDataException>().WithMessage($"*{message}*");
    }

    [Fact]
    public void DesignTargets_CoverEveryLevel()
    {
        DesignTargets targets = ShippedConfig.Economy.DesignTargets;
        for (int level = 1; level <= ShippedConfig.Economy.MaxLevel; level++)
        {
            targets.GoldPerHour.Should().ContainSingle(b => b.MinLevel <= level && level <= b.MaxLevel, $"gold band for level {level}");
            targets.DiamondsPerHour.Should().ContainSingle(b => b.MinLevel <= level && level <= b.MaxLevel, $"diamond band for level {level}");
        }
    }

    [Fact]
    public void Traders_ShippedProfiles_HaveZeroStockOverlap_AndCoverAllFourBiomes()
    {
        TraderCatalog catalog = TraderCatalog.LoadFromJson(ShippedConfig.Read("traders.json"), ShippedConfig.Items, ShippedConfig.Economy);
        catalog.Profiles.Should().HaveCount(9);
        TraderCatalog.StyleNames.Should().HaveCount(4);

        string[] expectedIds = ["ore_broker", "provisioner", "blacksmith", "merchant", "general", "scroll_merchant", "wanderer", "innkeeper", "angler"];
        foreach (string id in expectedIds)
        {
            catalog.TryGet(id, out _).Should().BeTrue($"profile '{id}' must exist in traders.json");
        }

        // A lone inn serves these far from any village, though a village stocks them too (ADR-212 D4).
        HashSet<uint> innAlsoSells = [];
        foreach (string code in (string[])["bread", "stew", "silk_bandage", "small_health_potion"])
        {
            ShippedConfig.Items.TryGetByCode(code, out ItemCatalogEntry? item).Should().BeTrue();
            _ = innAlsoSells.Add(item!.Id);
        }

        // The angler on a far pier sells what a fisher runs out of there (ADR-210 D5).
        HashSet<uint> anglerAlsoSells = [];
        foreach (string code in (string[])[
            "worm_bait", "shrimp_bait", "heavy_bait", "steady_bait", "rope", "cloth", "wood_plank", "wood_rod", "iron_rod"])
        {
            ShippedConfig.Items.TryGetByCode(code, out ItemCatalogEntry? item).Should().BeTrue();
            _ = anglerAlsoSells.Add(item!.Id);
        }

        Dictionary<uint, string> seenItems = [];
        foreach (TraderProfile profile in catalog.Profiles)
        {
            profile.Slots.Should().BeLessThanOrEqualTo(TraderCatalog.MaxSlots);
            // The wandering trader resells ingots and saplings on a rare visit (ADR-089 D4).
            foreach (TraderStockEntry entry in profile.Id == "wanderer" ? [] : profile.Entries)
            {
                if ((profile.Id == TraderProfiles.Innkeeper && innAlsoSells.Contains(entry.ItemId)) ||
                    (profile.Id == TraderProfiles.Angler && anglerAlsoSells.Contains(entry.ItemId)))
                {
                    continue;
                }

                seenItems.TryAdd(entry.ItemId, profile.Id).Should().BeTrue(
                    $"item {entry.ItemId} is stocked by '{seenItems.GetValueOrDefault(entry.ItemId)}' and '{profile.Id}'");
            }

            for (byte style = 0; style < TraderCatalog.StyleNames.Count; style++)
            {
                profile.Entries.Should().Contain(
                    e => e.AppliesTo(style),
                    $"profile '{profile.Id}' must have stock for biome style '{TraderCatalog.StyleNames[style]}'");
            }
        }
    }

    [Fact]
    public void Traders_ShippedBuybackSpecialization_CoversEverySellableItemWithoutOverlap()
    {
        TraderCatalog catalog = TraderCatalog.LoadFromJson(ShippedConfig.Read("traders.json"), ShippedConfig.Items, ShippedConfig.Economy);

        foreach (ItemCatalogEntry item in ShippedConfig.Items.All)
        {
            if (item.BasePrice <= 0)
            {
                continue;
            }

            // An inn and a lighthouse are second buyers out in the wild, beside whoever takes the goods in a village
            // (ADR-212 D4, ADR-210 D5).
            List<string> buyers = [];
            foreach (TraderProfile profile in catalog.Profiles)
            {
                if (profile.Id != TraderProfiles.Innkeeper && profile.Id != TraderProfiles.Angler && profile.AcceptsItem(item))
                {
                    buyers.Add(profile.Id);
                }
            }

            buyers.Should().ContainSingle(
                $"sellable item '{item.Code}' (category={item.Category}, tags=[{string.Join(",", item.Tags)}]) must be accepted by exactly one trader");
        }
    }

    [Fact]
    public void Traders_ShippedBuybackRatiosAndStockPrices_NeverAllowArbitrage()
    {
        TraderCatalog catalog = TraderCatalog.LoadFromJson(ShippedConfig.Read("traders.json"), ShippedConfig.Items, ShippedConfig.Economy);
        PriceBook prices = new(ShippedConfig.Items, ShippedConfig.Economy, ShippedConfig.CraftingFees, catalog);

        foreach (TraderProfile profile in catalog.Profiles)
        {
            foreach (TraderStockEntry entry in profile.Entries)
            {
                foreach (int level in new[] { 1, 30, 80 })
                {
                    long minBuyPrice = TraderStockRoller.UnitPrice(prices, new TraderStockSlot(entry.ItemId, 1, -profile.PriceVariancePercent), level);
                    long maxSellPrice = prices.GetMaxSellPrice(entry.ItemId);
                    minBuyPrice.Should().BeGreaterThan(maxSellPrice, $"buying '{entry.ItemId}' from '{profile.Id}' at min roll and selling anywhere must not mint gold");
                }
            }
        }
    }

    [Fact]
    public void LuckyWheel_Invariants_Hold()
    {
        LuckyWheelTable wheel = LuckyWheelTable.LoadFromJson(ShippedConfig.Read("lucky_wheel.json"), ShippedConfig.Items);
        Carbon.Economy.LuckyWheel.LuckyWheelOddsTable odds = Carbon.Economy.LuckyWheel.LuckyWheelOddsTable.LoadFromJson(
            ShippedConfig.Read("lucky_wheel_odds.json"),
            wheel);

        wheel.TicketItemCode.Should().Be("lucky_spin_ticket");
        wheel.SingleSpinCost.Should().Be(1);
        wheel.MultiSpinCount.Should().Be(10);
        wheel.MultiSpinCost.Should().Be(10);
        wheel.Wedges.Length.Should().Be(16);

        odds.IsConfigured.Should().BeTrue();
        odds.WedgeCount.Should().Be(wheel.Wedges.Length);
        odds.TotalWeight.Should().Be(10_000);

        for (int i = 0; i < wheel.Wedges.Length; i++)
        {
            LuckyWheelWedge wedge = wheel.Wedges[i];
            wedge.Index.Should().Be((byte)i);
            odds.GetWeight(i).Should().BePositive();
            wedge.Amount.Should().BePositive();
            if (wedge.RewardKind == LuckyWheelRewardKind.Item)
            {
                ItemCatalogEntry entry = Item(wedge.ItemId);
                wedge.Amount.Should().BeLessThanOrEqualTo(entry.MaxStack, $"wedge '{wedge.Code}' must fit in one free bag slot");
            }
        }
    }

    private static ItemCatalogEntry Item(uint id) =>
        ShippedConfig.Items.TryGet(id, out ItemCatalogEntry? item) ? item : throw new KeyNotFoundException(id.ToString(System.Globalization.CultureInfo.InvariantCulture));
}
