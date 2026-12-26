// Copyright (c) 2026 PPN Systems. All rights reserved.

using Carbon.Desktop.Hud.Inventory;
using FluentAssertions;
using Xunit;
using static Carbon.Desktop.Tests.WorldGameplaySceneInputTests;

namespace Carbon.Desktop.Tests;

/// <summary>
/// The creative catalog's presses: what each asks of the session and leaves in the window. The rig is
/// <see cref="WorldGameplaySceneInputTests"/>.
/// </summary>
public sealed class WorldCatalogPressTests
{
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
}
