// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Linq;
using Carbon.Contracts.Items.Storage;
using Carbon.Contracts.Items.Storage.S2C;
using Carbon.Desktop.Abstractions.Configuration.Synced;
using Carbon.Desktop.Abstractions.World.Ports;
using Carbon.Desktop.Hud.Build;
using Carbon.Desktop.Hud.Common.Frames;
using Carbon.Desktop.Hud.Crafting;
using Carbon.Desktop.Hud.Inventory;
using Carbon.Desktop.Networking.Economy;
using Carbon.Desktop.Tests.Fakes;
using Carbon.Graphics.Batching.Common;
using Carbon.Items.Catalog;
using Carbon.Items.Containers;
using Carbon.Items.Crafting;
using Carbon.Items.Definitions;
using Carbon.Maps.Building.Construction;
using Carbon.Testing;
using FluentAssertions;
using Xunit;

namespace Carbon.Desktop.Tests;

/// <summary>The crafting and build windows count the chests in reach (ADR-123).</summary>
public sealed class NearbyStorageDesktopTests
{
    private static readonly ItemRules s_rules = ItemRules.LoadShippedDefaults();

    [Theory]
    [InlineData(0, 0, 0)]
    [InlineData(0, 5, 5)]
    [InlineData(2, 0, 2)]
    [InlineData(2, 3, 5)]
    public void Compute_CountsBagAndStorageTogether(int inBag, int stored, int max)
    {
        CraftingRecipe recipe = PlankRecipe();
        int each = recipe.Ingredients[0].Quantity;
        View view = new(recipe.Ingredients[0].ItemId, stored * each);
        ItemSlot[] slots = new ItemSlot[PlayerInventoryLayout.TotalCapacity];
        if (inBag > 0)
        {
            slots[0] = new ItemSlot(recipe.Ingredients[0].ItemId, inBag * each);
        }

        CraftPlan plan = CraftPlan.Compute(new InventoryContainer(slots.Length), slots, recipe, s_rules.ItemCatalog, gold: 1000, fee: 0, stationInReach: true, view);

        plan.Max.Should().Be(max);
        plan.Block.Should().Be(max > 0 ? CraftBlock.None : CraftBlock.Materials);
    }

    [Fact]
    public void IngredientCount_ShowsStorageOnlyWhenItHoldsSome()
    {
        CraftingText text = new(1);

        text.IngredientCount(0, 2, 40, 5).Should().Be("2 + 40/5");
        text.IngredientCount(0, 2, 0, 5).Should().Be("2/5");
    }

    [Fact]
    public void HasAllMaterials_CountsStorage()
    {
        ItemCatalogEntry log = Entry(PlankRecipe().Ingredients[0].ItemId);
        ItemSlot[] slots = new ItemSlot[PlayerInventoryLayout.TotalCapacity];
        slots[0] = new ItemSlot(log.Id, 2);
        MaterialCost[] cost = [new(log.Code, 5)];

        BuildStock.Covers(new View(log.Id, 3), slots, cost).Should().BeTrue();
        BuildStock.Covers(new View(log.Id, 2), slots, cost).Should().BeFalse();
    }

    [Fact]
    public void WatchStorage_UnchangedPurposeEveryFrame_AllocatesNothing()
    {
        ChestSession session = new(Outbox.Offline, static (_, _, _) => { });
        session.WatchStorage(StorageWatchPurpose.None);

        AllocationResult window = AllocationProbe.Measure(100, warmupIterations: 100, _ => session.WatchStorage(StorageWatchPurpose.None));

        window.Bytes.Should().Be(0L, window.ToString());
    }

    [Fact]
    public void TotalsPushedAfterTheWindowClosed_AreDropped()
    {
        ChestSession session = new(Outbox.Offline, static (_, _, _) => { });
        using NearbyStorageChangedEvent packet = new() { Items = [new NearbyItemWire { ItemId = 7, Total = 9 }] };

        session.OnNearbyStorageChangedEvent(packet);

        session.CountInStorage(7).Should().Be(0);
    }

    [Fact]
    public void ForgetWatch_DropsTheTotalsOfTheWorldLeft_AndTakesNoMore()
    {
        ChestSession session = new(Outbox.Offline, static (_, _, _) => { });
        using NearbyStorageChangedEvent packet = new() { Items = [new NearbyItemWire { ItemId = 7, Total = 9 }] };
        session.Remember(StorageWatchPurpose.Building);
        session.OnNearbyStorageChangedEvent(packet);
        session.CountInStorage(7).Should().Be(9);

        session.ForgetWatch();
        session.OnNearbyStorageChangedEvent(packet);

        session.CountInStorage(7).Should().Be(0);
    }

    [Theory]
    [InlineData(1280, 720)]
    [InlineData(1920, 1080)]
    public void QuickStackButton_SitsBesideTheSortButton(int width, int height)
    {
        PlayerModalLayout layout = PlayerModalTabs.ComputeCompactLayout(width, height);
        RectangleF stack = InventoryModalLayout.GetQuickStackButtonRect(in layout);
        RectangleF sort = InventoryModalLayout.GetSortButtonRect(in layout);

        stack.Right.Should().BeLessThan(sort.X);
        stack.X.Should().BeGreaterThan(layout.Ox);
        stack.Y.Should().Be(sort.Y);
    }

    private static CraftingRecipe PlankRecipe() =>
        s_rules.Recipes.All.ToArray().First(r => r.Ingredients.Count == 1 && r.Output.ItemId == s_rules.ItemCatalog.ResolveId("wood_plank"));

    private static ItemCatalogEntry Entry(uint itemId) =>
        s_rules.ItemCatalog.TryGet(itemId, out ItemCatalogEntry? entry) ? entry : throw new InvalidOperationException();

    private sealed class View(uint itemId, int stored) : IWorldInventoryView
    {
        public SyncedItemCatalog Items { get; } = new();

        public SyncedFoodCatalog Foods { get; } = new();

        public byte SelectedHotbarSlot => 0;

        public InventoryContainer Inventory { get; } = new(PlayerInventoryLayout.TotalCapacity);

        public int CountInStorage(uint id) => id == itemId ? stored : 0;

        public void CopyInventorySlots(Span<ItemSlot> destination) => this.Inventory.Slots.CopyTo(destination);
    }
}
