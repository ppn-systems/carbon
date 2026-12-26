// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Collections.Generic;
using System.Globalization;
using System.Numerics;
using Carbon.Contracts.Common;
using Carbon.Desktop.Hud.Character;
using Carbon.Desktop.Hud.Inventory;
using Carbon.Graphics.Windowing.Input;
using Carbon.Items.Containers;
using FluentAssertions;
using NSubstitute;
using Silk.NET.Input;
using Xunit;

namespace Carbon.Desktop.Tests;

/// <summary>The creative catalog's presses: what each asks of the session and leaves in the window.</summary>
public sealed partial class WorldGameplaySceneInputTests
{
    /// <summary>What a catalog press lands on.</summary>
    public enum CatalogTarget
    {
        /// <summary>The search box.</summary>
        Search,
        /// <summary>The search box's clear button.</summary>
        Clear,
        /// <summary>The destroy slot.</summary>
        Trash,
        /// <summary>A category tab.</summary>
        Tab,
        /// <summary>The first item of the grid.</summary>
        Item,
        /// <summary>A hotbar slot of the window.</summary>
        Slot,
        /// <summary>The window where nothing is.</summary>
        Inside,
        /// <summary>Beside the window.</summary>
        Outside,
    }

    /// <summary>What the pointer carries at the press.</summary>
    public enum Carrying
    {
        /// <summary>Nothing.</summary>
        Nothing,
        /// <summary>A catalog item other than the first of the grid.</summary>
        Catalog,
        /// <summary>The first item of the grid.</summary>
        Same,
        /// <summary>A bag stack.</summary>
        Bag,
    }

    private static readonly CreativeCatalogCategory[] s_otherCategories =
    [
        CreativeCatalogCategory.WeaponsAndTools,
        CreativeCatalogCategory.ArmorAndAccessories,
        CreativeCatalogCategory.MaterialsAndOres,
        CreativeCatalogCategory.FoodAndAlchemy,
        CreativeCatalogCategory.TomesAndSpecial,
    ];

    /// <summary>Gets the table: tab, target, what is carried, then left, shift and left, right.</summary>
    public static TheoryData<int, CatalogTarget, Carrying, string, string, string> CatalogTableRows => new()
    {
        { 0, CatalogTarget.Search, Carrying.Nothing, "search", "search", "" },
        { 0, CatalogTarget.Search, Carrying.Catalog, "carry=otherx2 search", "carry=otherx2 search", "" },
        { 0, CatalogTarget.Search, Carrying.Same, "carry=firstx2 search", "carry=firstx2 search", "" },
        { 0, CatalogTarget.Search, Carrying.Bag, "search", "search", "" },
        { 0, CatalogTarget.Clear, Carrying.Nothing, "search", "search", "" },
        { 0, CatalogTarget.Clear, Carrying.Catalog, "carry=otherx2 search", "carry=otherx2 search", "" },
        { 0, CatalogTarget.Clear, Carrying.Same, "carry=firstx2 search", "carry=firstx2 search", "" },
        { 0, CatalogTarget.Clear, Carrying.Bag, "search", "search", "" },
        { 0, CatalogTarget.Trash, Carrying.Nothing, "", "TryCreativeSpawnItem(0,0,0,ClearBackpack)", "" },
        { 0, CatalogTarget.Trash, Carrying.Catalog, "", "", "" },
        { 0, CatalogTarget.Trash, Carrying.Same, "", "", "" },
        { 0, CatalogTarget.Trash, Carrying.Bag, "", "TryCreativeSpawnItem(0,0,0,ClearBackpack)", "" },
        { 0, CatalogTarget.Tab, Carrying.Nothing, "tab=All search", "tab=All search", "" },
        { 0, CatalogTarget.Tab, Carrying.Catalog, "carry=otherx2 tab=All search", "carry=otherx2 tab=All search", "" },
        { 0, CatalogTarget.Tab, Carrying.Same, "carry=firstx2 tab=All search", "carry=firstx2 tab=All search", "" },
        { 0, CatalogTarget.Tab, Carrying.Bag, "tab=All search", "tab=All search", "" },
        { 0, CatalogTarget.Item, Carrying.Nothing, "carry=firstx1", "TryCreativeSpawnItem(first,20,0,AddToBag)", "TryCreativeSpawnItem(first,1,0,AddToBag)" },
        { 0, CatalogTarget.Item, Carrying.Catalog, "", "TryCreativeSpawnItem(first,20,0,AddToBag)", "" },
        { 0, CatalogTarget.Item, Carrying.Same, "carry=firstx3", "TryCreativeSpawnItem(first,20,0,AddToBag)", "" },
        { 0, CatalogTarget.Item, Carrying.Bag, "carry=firstx1", "TryCreativeSpawnItem(first,20,0,AddToBag)", "TryCreativeSpawnItem(first,1,0,AddToBag)" },
        { 0, CatalogTarget.Slot, Carrying.Nothing, "bag=0", "TryQuickMoveInventorySlot(0)", "TryQuickMoveInventorySlot(0)" },
        { 0, CatalogTarget.Slot, Carrying.Catalog, "TryCreativeSpawnItem(other,2,0,SetSlot)", "TryCreativeSpawnItem(other,2,0,SetSlot) carry=otherx2", "TryCreativeSpawnItem(other,1,0,SetSlot) carry=otherx2" },
        { 0, CatalogTarget.Slot, Carrying.Same, "TryCreativeSpawnItem(first,2,0,SetSlot)", "TryCreativeSpawnItem(first,2,0,SetSlot) carry=firstx2", "TryCreativeSpawnItem(first,1,0,SetSlot) carry=firstx2" },
        { 0, CatalogTarget.Slot, Carrying.Bag, "bag=0", "TryQuickMoveInventorySlot(0)", "TryQuickMoveInventorySlot(0)" },
        { 0, CatalogTarget.Inside, Carrying.Nothing, "", "", "" },
        { 0, CatalogTarget.Inside, Carrying.Catalog, "carry=otherx2", "carry=otherx2", "" },
        { 0, CatalogTarget.Inside, Carrying.Same, "carry=firstx2", "carry=firstx2", "" },
        { 0, CatalogTarget.Inside, Carrying.Bag, "", "", "" },
        { 0, CatalogTarget.Outside, Carrying.Nothing, "closed", "closed", "" },
        { 0, CatalogTarget.Outside, Carrying.Catalog, "closed", "closed", "" },
        { 0, CatalogTarget.Outside, Carrying.Same, "closed", "closed", "" },
        { 0, CatalogTarget.Outside, Carrying.Bag, "closed", "closed", "" },
        { 6, CatalogTarget.Search, Carrying.Nothing, "search", "search", "" },
        { 6, CatalogTarget.Search, Carrying.Catalog, "carry=otherx2 search", "carry=otherx2 search", "" },
        { 6, CatalogTarget.Search, Carrying.Same, "carry=firstx2 search", "carry=firstx2 search", "" },
        { 6, CatalogTarget.Search, Carrying.Bag, "search", "search", "" },
        { 6, CatalogTarget.Clear, Carrying.Nothing, "search", "search", "" },
        { 6, CatalogTarget.Clear, Carrying.Catalog, "carry=otherx2 search", "carry=otherx2 search", "" },
        { 6, CatalogTarget.Clear, Carrying.Same, "carry=firstx2 search", "carry=firstx2 search", "" },
        { 6, CatalogTarget.Clear, Carrying.Bag, "search", "search", "" },
        { 6, CatalogTarget.Trash, Carrying.Nothing, "", "TryCreativeSpawnItem(0,0,0,ClearBackpack)", "" },
        { 6, CatalogTarget.Trash, Carrying.Catalog, "", "", "" },
        { 6, CatalogTarget.Trash, Carrying.Same, "", "", "" },
        { 6, CatalogTarget.Trash, Carrying.Bag, "", "TryCreativeSpawnItem(0,0,0,ClearBackpack)", "" },
        { 6, CatalogTarget.Tab, Carrying.Nothing, "search", "search", "" },
        { 6, CatalogTarget.Tab, Carrying.Catalog, "carry=otherx2 search", "carry=otherx2 search", "" },
        { 6, CatalogTarget.Tab, Carrying.Same, "carry=firstx2 search", "carry=firstx2 search", "" },
        { 6, CatalogTarget.Tab, Carrying.Bag, "search", "search", "" },
        { 6, CatalogTarget.Item, Carrying.Nothing, "carry=firstx1", "TryCreativeSpawnItem(first,1,0,AddToBag)", "TryCreativeSpawnItem(first,1,0,AddToBag)" },
        { 6, CatalogTarget.Item, Carrying.Catalog, "", "TryCreativeSpawnItem(first,1,0,AddToBag)", "" },
        { 6, CatalogTarget.Item, Carrying.Same, "carry=firstx1", "TryCreativeSpawnItem(first,1,0,AddToBag)", "" },
        { 6, CatalogTarget.Item, Carrying.Bag, "carry=firstx1", "TryCreativeSpawnItem(first,1,0,AddToBag)", "TryCreativeSpawnItem(first,1,0,AddToBag)" },
        { 6, CatalogTarget.Slot, Carrying.Nothing, "bag=0", "TryQuickMoveInventorySlot(0)", "TryQuickMoveInventorySlot(0)" },
        { 6, CatalogTarget.Slot, Carrying.Catalog, "TryCreativeSpawnItem(other,2,0,SetSlot)", "TryCreativeSpawnItem(other,2,0,SetSlot) carry=otherx2", "TryCreativeSpawnItem(other,1,0,SetSlot) carry=otherx2" },
        { 6, CatalogTarget.Slot, Carrying.Same, "TryCreativeSpawnItem(first,2,0,SetSlot)", "TryCreativeSpawnItem(first,2,0,SetSlot) carry=firstx2", "TryCreativeSpawnItem(first,1,0,SetSlot) carry=firstx2" },
        { 6, CatalogTarget.Slot, Carrying.Bag, "bag=0", "TryQuickMoveInventorySlot(0)", "TryQuickMoveInventorySlot(0)" },
        { 6, CatalogTarget.Inside, Carrying.Nothing, "", "", "" },
        { 6, CatalogTarget.Inside, Carrying.Catalog, "carry=otherx2", "carry=otherx2", "" },
        { 6, CatalogTarget.Inside, Carrying.Same, "carry=firstx2", "carry=firstx2", "" },
        { 6, CatalogTarget.Inside, Carrying.Bag, "", "", "" },
        { 6, CatalogTarget.Outside, Carrying.Nothing, "closed", "closed", "" },
        { 6, CatalogTarget.Outside, Carrying.Catalog, "closed", "closed", "" },
        { 6, CatalogTarget.Outside, Carrying.Same, "closed", "closed", "" },
        { 6, CatalogTarget.Outside, Carrying.Bag, "closed", "closed", "" },
        { 7, CatalogTarget.Search, Carrying.Nothing, "", "", "" },
        { 7, CatalogTarget.Search, Carrying.Catalog, "carry=otherx2", "carry=otherx2", "" },
        { 7, CatalogTarget.Search, Carrying.Same, "carry=firstx2", "carry=firstx2", "" },
        { 7, CatalogTarget.Search, Carrying.Bag, "", "", "" },
        { 7, CatalogTarget.Clear, Carrying.Nothing, "TrySortInventory()", "TrySortInventory()", "" },
        { 7, CatalogTarget.Clear, Carrying.Catalog, "carry=otherx2", "carry=otherx2", "" },
        { 7, CatalogTarget.Clear, Carrying.Same, "carry=firstx2", "carry=firstx2", "" },
        { 7, CatalogTarget.Clear, Carrying.Bag, "TrySortInventory()", "TrySortInventory()", "" },
        { 7, CatalogTarget.Trash, Carrying.Nothing, "", "TryCreativeSpawnItem(0,0,0,ClearBackpack)", "" },
        { 7, CatalogTarget.Trash, Carrying.Catalog, "", "", "" },
        { 7, CatalogTarget.Trash, Carrying.Same, "", "", "" },
        { 7, CatalogTarget.Trash, Carrying.Bag, "", "TryCreativeSpawnItem(0,0,0,ClearBackpack)", "" },
        { 7, CatalogTarget.Tab, Carrying.Nothing, "tab=All search", "tab=All search", "" },
        { 7, CatalogTarget.Tab, Carrying.Catalog, "carry=otherx2 tab=All search", "carry=otherx2 tab=All search", "" },
        { 7, CatalogTarget.Tab, Carrying.Same, "carry=firstx2 tab=All search", "carry=firstx2 tab=All search", "" },
        { 7, CatalogTarget.Tab, Carrying.Bag, "tab=All search", "tab=All search", "" },
        { 7, CatalogTarget.Item, Carrying.Nothing, "", "TryQuickMoveInventorySlot(36)", "TryQuickMoveInventorySlot(36)" },
        { 7, CatalogTarget.Item, Carrying.Catalog, "TryCreativeSpawnItem(other,2,36,SetSlot)", "TryCreativeSpawnItem(other,2,36,SetSlot) carry=otherx2", "TryCreativeSpawnItem(other,1,36,SetSlot) carry=otherx2" },
        { 7, CatalogTarget.Item, Carrying.Same, "TryCreativeSpawnItem(first,2,36,SetSlot)", "TryCreativeSpawnItem(first,2,36,SetSlot) carry=firstx2", "TryCreativeSpawnItem(first,1,36,SetSlot) carry=firstx2" },
        { 7, CatalogTarget.Item, Carrying.Bag, "", "TryQuickMoveInventorySlot(36)", "TryQuickMoveInventorySlot(36)" },
        { 7, CatalogTarget.Slot, Carrying.Nothing, "bag=0", "TryQuickMoveInventorySlot(0)", "TryQuickMoveInventorySlot(0)" },
        { 7, CatalogTarget.Slot, Carrying.Catalog, "TryCreativeSpawnItem(other,2,0,SetSlot)", "TryCreativeSpawnItem(other,2,0,SetSlot) carry=otherx2", "TryCreativeSpawnItem(other,1,0,SetSlot) carry=otherx2" },
        { 7, CatalogTarget.Slot, Carrying.Same, "TryCreativeSpawnItem(first,2,0,SetSlot)", "TryCreativeSpawnItem(first,2,0,SetSlot) carry=firstx2", "TryCreativeSpawnItem(first,1,0,SetSlot) carry=firstx2" },
        { 7, CatalogTarget.Slot, Carrying.Bag, "bag=0", "TryQuickMoveInventorySlot(0)", "TryQuickMoveInventorySlot(0)" },
        { 7, CatalogTarget.Inside, Carrying.Nothing, "", "", "" },
        { 7, CatalogTarget.Inside, Carrying.Catalog, "carry=otherx2", "carry=otherx2", "" },
        { 7, CatalogTarget.Inside, Carrying.Same, "carry=firstx2", "carry=firstx2", "" },
        { 7, CatalogTarget.Inside, Carrying.Bag, "", "", "" },
        { 7, CatalogTarget.Outside, Carrying.Nothing, "closed", "closed", "" },
        { 7, CatalogTarget.Outside, Carrying.Catalog, "closed", "closed", "" },
        { 7, CatalogTarget.Outside, Carrying.Same, "closed", "closed", "" },
        { 7, CatalogTarget.Outside, Carrying.Bag, "closed", "closed", "" },
    };

    [Theory]
    [MemberData(nameof(CatalogTableRows))]
    public void ACatalogPress_DoesWhatTheTableSays(int tab, CatalogTarget target, Carrying carrying, string left, string shiftLeft, string right)
    {
        string[] cells = [left, shiftLeft, right];
        for (int press = 0; press < cells.Length; press++)
        {
            using WorldGameplaySceneInputTests rig = new();
            rig.CatalogPress((CreativeCatalogCategory)tab, target, carrying, press).Should().Be(cells[press], $"press {press}");
        }
    }

    // A category tab shows other items, with their own stack sizes, and is otherwise the same page.
    [Theory]
    [InlineData(CatalogTarget.Search, Carrying.Nothing)]
    [InlineData(CatalogTarget.Clear, Carrying.Bag)]
    [InlineData(CatalogTarget.Slot, Carrying.Catalog)]
    [InlineData(CatalogTarget.Inside, Carrying.Catalog)]
    [InlineData(CatalogTarget.Outside, Carrying.Catalog)]
    [InlineData(CatalogTarget.Trash, Carrying.Bag)]
    public void EveryCategoryTab_TakesAPressAsTheFirstOneDoes(CatalogTarget target, Carrying carrying)
    {
        for (int press = 0; press < 3; press++)
        {
            string first;
            using (WorldGameplaySceneInputTests rig = new())
            {
                first = rig.CatalogPress(CreativeCatalogCategory.BuildingAndStations, target, carrying, press);
            }

            foreach (CreativeCatalogCategory tab in s_otherCategories)
            {
                using WorldGameplaySceneInputTests rig = new();
                rig.CatalogPress(tab, target, carrying, press).Should().Be(first, $"press {press} on {tab}");
            }
        }
    }

    // press: 0 left, 1 shift and left, 2 right.
    private string CatalogPress(CreativeCatalogCategory tab, CatalogTarget target, Carrying carrying, int press)
    {
        _session.Items.Returns(new Abstractions.Configuration.Synced.SyncedItemCatalog());
        _session.Foods.Returns(new Abstractions.Configuration.Synced.SyncedFoodCatalog());
        _session.LocalCharacterTraits.Returns(CharacterTraits.CreativeMode);
        _session.IsLocalPlayerCreative.Returns(true);
        _fake.Inventory[0] = new ItemSlot(160U, 5);
        _fake.Inventory[1] = new ItemSlot(160U, 3);
        this.Press(Key.E);
        _scene.HudRenderer!.PlayerWindow.IsOpen.Should().BeTrue();
        this.Hud.IsCreativeMode = true;
        CreativeCatalogState catalog = _scene.HudRenderer!.InventoryTab.Creative;
        catalog.ActiveCategory = tab;
        PlayerModalLayout layout = InventoryModalLayout.Compute(1280, 720, showCreativeCatalog: true);
        IReadOnlyList<Items.Definitions.ItemCatalogEntry> items = catalog.GetFilteredItems(_fake.Inner.Items.Rules.ItemCatalog);
        ushort first = items.Count > 0 ? (ushort)items[0].Id : (ushort)160;
        if (carrying == Carrying.Bag)
        {
            this.Click(MouseButton.Left, Centre(InventoryModalLayout.GetSlotRect(in layout, 1)));
            _scene.HudRenderer!.InventoryTab.CarriedSlot.Should().Be(1);
        }
        else if (carrying != Carrying.Nothing)
        {
            catalog.CarriedItemId = carrying == Carrying.Same ? first : (ushort)(first + 1);
            catalog.CarriedQuantity = 2;
        }

        Vector2 at = target switch
        {
            CatalogTarget.Search => Centre(CreativeCatalogLayout.GetSearchBoxRect(in layout)) - new Vector2(30f, 0f),
            CatalogTarget.Clear => Centre(CreativeCatalogLayout.GetClearSearchRect(in layout)),
            CatalogTarget.Trash => Centre(CreativeCatalogLayout.GetDestroySlotRect(in layout)),
            CatalogTarget.Tab => Centre(CreativeCatalogLayout.GetTabRect(in layout, (int)CreativeCatalogCategory.All, active: false)),
            CatalogTarget.Item => Centre(CreativeCatalogLayout.GetGridSlotRect(in layout, 0)),
            CatalogTarget.Slot => Centre(InventoryModalLayout.GetSlotRect(in layout, 0)),
            CatalogTarget.Inside => new Vector2(layout.Ox + 5f, layout.Oy + 5f),
            CatalogTarget.Outside => s_beside,
            _ => throw new ArgumentOutOfRangeException(nameof(target), target, null),
        };

        catalog.SearchInput.IsFocused = false;
        this.Move(at);
        this.Frame();
        _session.ClearReceivedCalls();
        _fake.Inner.ClearReceivedCalls();
        bool[] keys = new bool[512];
        keys[(int)Key.ShiftLeft] = press == 1;
        _keyboard = new KeyboardSnapshot(keys, (bool[])keys.Clone());
        bool[] down = new bool[8];
        down[(int)(press == 2 ? MouseButton.Right : MouseButton.Left)] = true;
        _mouse = new MouseSnapshot(at, at, Vector2.Zero, down, new bool[8]);
        this.Frame();

        List<string> effects = [];
        foreach (NSubstitute.Core.ICall call in _session.ReceivedCalls())
        {
            string name = call.GetMethodInfo().Name;
            if (name.StartsWith("Try", StringComparison.Ordinal) && !name.StartsWith("TryTake", StringComparison.Ordinal))
            {
                object?[] arguments = call.GetArguments();
                if (name == "TryCreativeSpawnItem")
                {
                    ushort id = (ushort)arguments[0]!;
                    arguments[0] = id == first ? "first" : id == first + 1 ? "other" : id;
                }

                effects.Add($"{name}({string.Join(',', arguments)})");
            }
        }

        if (catalog.CarriedItemId != 0)
        {
            string id = catalog.CarriedItemId == first ? "first" : catalog.CarriedItemId == first + 1 ? "other" : "item";
            effects.Add(string.Create(CultureInfo.InvariantCulture, $"carry={id}x{catalog.CarriedQuantity}"));
        }

        if (_scene.HudRenderer!.InventoryTab.CarriedSlot >= 0)
        {
            effects.Add(string.Create(CultureInfo.InvariantCulture, $"bag={_scene.HudRenderer!.InventoryTab.CarriedSlot}"));
        }

        if (catalog.ActiveCategory != tab)
        {
            effects.Add($"tab={catalog.ActiveCategory}");
        }

        if (catalog.SearchInput.IsFocused)
        {
            effects.Add("search");
        }

        if (_scene.HudRenderer!.InventoryDialog.IsOpen)
        {
            effects.Add("dialog");
        }

        if (!_scene.HudRenderer!.PlayerWindow.IsOpen)
        {
            effects.Add("closed");
        }

        return string.Join(' ', effects);
    }
}
