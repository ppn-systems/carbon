// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.IO;
using System.Linq;
using Carbon.Configuration;
using Carbon.Configuration.Catalog;
using Carbon.Contracts.Items.Inventory;
using Carbon.Desktop.Abstractions.Configuration.Synced;
using Carbon.Desktop.Abstractions.Localization;
using Carbon.Desktop.Hud.Common.Frames;
using Carbon.Desktop.Hud.Composition;
using Carbon.Desktop.Hud.Crafting;
using Carbon.Desktop.Hud.Crafting.Recipes;
using Carbon.Desktop.Hud.Elements;
using Carbon.Desktop.Hud.ItemCells.Cards;
using Carbon.Desktop.Tests.Fakes;
using Carbon.Desktop.VectorArt;
using Carbon.Economy;
using Carbon.Graphics.OpenGL.Abstractions;
using Carbon.Items.Catalog;
using Carbon.Items.Containers;
using Carbon.Items.Crafting;
using Carbon.Items.Definitions;
using Carbon.Testing;
using FluentAssertions;
using NSubstitute;
using Xunit;

namespace Carbon.Desktop.Tests;

[Collection("GameText")]
public sealed class CraftingExplainTests
{
    private static readonly ItemRules s_rules = ItemRules.LoadShippedDefaults();

    [Fact]
    public void TryGetCraftingFee_AfterSync_IsTheFeeTheServerChargesForEveryRecipe()
    {
        GameEconomy server = GameEconomy.LoadFromDirectory(RepositoryPaths.ConfigDirectory);
        SyncedItemCatalog client = new();
        client.TryGetCraftingFee(server.Recipes.All[0], out _).Should().BeFalse("nothing is shown before the sync");

        client.Apply(Catalog("items", "recipes", "enhancement", "repair", "crafting_fees")).Should().BeTrue();

        foreach (CraftingRecipe recipe in client.Rules.Recipes.All)
        {
            client.TryGetCraftingFee(recipe, out long fee).Should().BeTrue();
            fee.Should().Be(server.Prices.GetCraftingFee(server.Recipes.All.ToArray().Single(r => r.Id == recipe.Id)), "recipe {0}", recipe.Id);
        }
    }

    [Theory]
    [InlineData(false, 0, 1000, 0, "Station")]
    [InlineData(true, 0, 1000, 0, "Materials")]
    [InlineData(true, 20, 4, 0, "Gold")]
    [InlineData(true, 20, 17, 3, "None")]
    [InlineData(true, 20, 0, 0, "Gold")]
    [InlineData(true, 20, 1000, 20, "None")]
    [InlineData(true, 900, 100000, 64, "None")]
    public void Compute_IsLimitedByStationMaterialsGoldAndTheRequestCap(bool inReach, int wood, long gold, int max, string block)
    {
        CraftingRecipe recipe = PlankRecipe();
        ItemSlot[] slots = new ItemSlot[PlayerInventoryLayout.TotalCapacity];
        for (int i = 0; wood > 0; i++, wood -= 100)
        {
            slots[i] = new ItemSlot(recipe.Ingredients[0].ItemId, Math.Min(100, wood) / recipe.Ingredients[0].Quantity * recipe.Ingredients[0].Quantity);
        }

        CraftPlan plan = CraftPlan.Compute(new InventoryContainer(slots.Length), slots, recipe, s_rules.ItemCatalog, gold, fee: 5, inReach);

        plan.Block.ToString().Should().Be(block);
        plan.Max.Should().Be(max);
    }

    [Fact]
    public void SharesOutput_HoldsOnlyWhileAnotherListedRecipeMakesTheSameItem()
    {
        CraftingRecipe[] recipes = [.. s_rules.Recipes.All.ToArray().GroupBy(r => r.Output.ItemId).First(g => g.Count() > 1).Take(2)];
        CraftList list = new();
        _ = list.Refresh((recipes, 0, 0, null, false, string.Empty), recipes.Length, static _ => 0);
        list.SharesOutput(recipes, 0).Should().BeTrue("their rows read alike but for what goes in");

        _ = list.Refresh((recipes, 1, 0, null, false, string.Empty), recipes.Length, static i => i == 0 ? 0 : -1);

        list.SharesOutput(recipes, 0).Should().BeFalse("its twin is filtered out");
    }

    [Fact]
    public void Compute_NoRoomForTheOutput_BlocksOnRoom()
    {
        CraftingRecipe recipe = s_rules.Recipes.All.ToArray().First(r => s_rules.GetMaxStackSize(r.Output.ItemId) == 1);

        // Every slot holds more of an ingredient than one craft takes, so crafting frees none of them.
        ItemSlot[] slots = new ItemSlot[PlayerInventoryLayout.TotalCapacity];
        for (int i = 0; i < slots.Length; i++)
        {
            RecipeIngredient ingredient = recipe.Ingredients[i % recipe.Ingredients.Count];
            slots[i] = new ItemSlot(ingredient.ItemId, ingredient.Quantity + 1);
        }

        CraftPlan plan = CraftPlan.Compute(new InventoryContainer(slots.Length), slots, recipe, s_rules.ItemCatalog, gold: 1000, fee: 0, stationInReach: true);

        plan.Should().Be(new CraftPlan(0, CraftBlock.Room));
    }

    [Theory]
    [InlineData("Kiếm Đồng", "kiem dong")]
    [InlineData("Bình Máu Nhỏ", "binh mau nho")]
    [InlineData("Iron Sword", "iron sword")]
    public void Fold_DropsVietnameseAccentsAndCase(string name, string folded) => SearchFold.Fold(name).Should().Be(folded);

    [Fact]
    public void Matches_QueryWithAndWithoutAccents_FindsTheSameRecipes()
    {
        _ = GameText.Initialize("vi");
        try
        {
            SyncedItemCatalog items = new();
            items.Apply(Catalog("items", "recipes", "enhancement", "repair", "crafting_fees")).Should().BeTrue();
            int count = items.Rules.Recipes.All.Length;
            RecipeSearch search = new();

            search.SetQuery("Giáp Ngực Sắt").Should().BeTrue();
            int[] accented = [.. Enumerable.Range(0, count).Where(i => search.Matches(items, i))];
            search.SetQuery("giap nguc sat").Should().BeTrue();

            accented.Should().NotBeEmpty();
            Enumerable.Range(0, count).Where(i => search.Matches(items, i)).Should().Equal(accented);
            search.SetQuery("no such thing");
            Enumerable.Range(0, count).Should().NotContain(i => search.Matches(items, i));
        }
        finally
        {
            _ = GameText.Initialize("en");
        }
    }

    [Fact]
    public void Summary_AccessoryAtForgeLevel_ShowsTheStatsTheCalculatorApplies()
    {
        ItemArchetype ring = Find(d => d.Category == ItemCategory.Accessory && d.BonusHealth > 0f);
        string summary = ItemSummary.Of(new SyncedItemCatalog(), ring.Id, null);

        string health = GameText.Format("tooltip.bonus_hp", new TextArg("value", (long)MathF.Round(ring.BonusHealth)));
        summary.Should().Contain(health).And.NotContain(GameText.Get("tooltip.accessory"));
    }

    [Fact]
    public void Update_GearAgainstWorn_ShowsSignedDifferencesAndRebuildsWhenTheWornPieceChanges()
    {
        SyncedItemCatalog items = new();
        ItemArchetype[] chests = [.. Enumerable.Range(1, 1000).Select(i => items.Rules.Items.TryGet((uint)i, out ItemArchetype? d) ? d : null)
            .Where(d => d is { Category: ItemCategory.Armor, EquipSlot: EquipmentSlotKind.Chest }).Select(d => d!).OrderBy(d => d.ArmorDefense)];
        ItemArchetype weak = chests[0];
        ItemArchetype strong = chests[^1];
        ItemSlot[] slots = new ItemSlot[PlayerInventoryLayout.TotalCapacity];
        slots[0] = new ItemSlot(strong.Id, 1, Durability: strong.MaxDurability);
        slots[PlayerInventoryLayout.ChestSlot] = new ItemSlot(weak.Id, 1, Durability: weak.MaxDurability);
        ItemCard card = new();
        long delta = (long)MathF.Round(strong.ArmorDefense) - (long)MathF.Round(weak.ArmorDefense);
        string defense = GameText.Get("tooltip.stat.defense");

        card.Fill(items, null, in slots[0], 0, slots, -1);
        ItemCardRow row = Rows(card).Single(r => r.Text == defense);
        (row.Sign, row.Delta, row.Better).Should().Be((1, delta.ToString(System.Globalization.CultureInfo.InvariantCulture), true));

        slots[PlayerInventoryLayout.ChestSlot] = slots[PlayerInventoryLayout.ChestSlot] with { UpgradeLevel = 3 };
        int before = card.Content.Version;
        card.Fill(items, null, in slots[0], 0, slots, -1);
        card.Content.Version.Should().NotBe(before, "the compared piece is part of the cache key");

        slots[PlayerInventoryLayout.ChestSlot] = slots[0];
        card.Fill(items, null, in slots[0], 0, slots, -1);
        Rows(card).Should().NotContain(r => r.Sign != 0);
        card.Content.Compares.Should().BeFalse("without a difference there is no column for one");

        card.Fill(items, null, in slots[PlayerInventoryLayout.ChestSlot], PlayerInventoryLayout.ChestSlot, slots, -1);
        card.Content.Compares.Should().BeFalse("the worn piece is not compared with itself");
    }

    [Fact]
    public void IsCapturingText_FocusedRecipeSearch_HoldsTheKeyboardOnlyWhileTheCraftingTabIsOpen()
    {
        HudUiState state = new();
        using HudOverlayRenderer hud = new(QuietWorld.Session(), Substitute.For<IGraphicsDevice>(), new HudStores(string.Empty), Substitute.For<IVectorArtLibrary>(), state);
        state.Windows.Open(hud.PlayerWindow);
        hud.PlayerWindow.ActiveTab = PlayerModalTab.Crafting;
        hud.CraftingTab.Search.IsFocused = true;

        state.IsCapturingText.Should().BeTrue();
        hud.PlayerWindow.ActiveTab = PlayerModalTab.Inventory;
        state.IsCapturingText.Should().BeFalse();
    }

    private static CraftingRecipe PlankRecipe()
    {
        CraftingRecipe[] all = s_rules.Recipes.All.ToArray();
        return all.First(r => r.Ingredients.Count == 1 && r.Ingredients[0].Quantity == 1 && s_rules.GetMaxStackSize(r.Output.ItemId) >= 99 && r.Output.Quantity == 1);
    }

    private static ItemArchetype Find(Func<ItemArchetype, bool> match) =>
        Enumerable.Range(1, 1000).Select(i => s_rules.Items.TryGet((uint)i, out ItemArchetype? d) ? d : null).First(d => d is not null && match(d))!;

    internal static ConfigCatalog Catalog(params string[] names) =>
        new(1, names.Select(Entry));

    private static ConfigCatalogEntry Entry(string name)
    {
        byte[] json = File.ReadAllBytes(Path.Combine(RepositoryPaths.ConfigDirectory, name + ".json"));
        return new ConfigCatalogEntry(name, ConfigContentHash.Compute(json), 1, json);
    }

    private static ItemCardRow[] Rows(ItemCard card) => [.. card.Content.Rows];
}
