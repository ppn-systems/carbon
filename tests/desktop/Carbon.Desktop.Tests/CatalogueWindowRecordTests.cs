// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Collections.Generic;
using System.Numerics;
using Carbon.Desktop.Hud.Character;
using Carbon.Desktop.Hud.Inventory;
using Carbon.Items.Catalog;
using Carbon.Graphics.Batching.Common;
using FluentAssertions;
using Xunit;

namespace Carbon.Desktop.Tests;

/// <summary>
/// The frames of the creative catalogue as they were before the window was split into parts (prompt 268): every tab, what
/// is under the pointer, a scrolled and a searched grid and a carried stack.
/// </summary>
[Collection("GameText")]
public sealed class CatalogueWindowRecordTests : BagRecordTestBase
{
    [Fact]
    public void TheCatalogue_DrawsTheRecordedFrames()
    {
        Dictionary<string, string> actual = new(StringComparer.Ordinal);
        foreach ((int width, int height) in Views)
        {
            this.RecordCreative(actual, width, height);
        }

        actual.Should().BeEquivalentTo(s_frames);
    }

    private void RecordCreative(Dictionary<string, string> record, int width, int height)
    {
        this.Creative(true);
        CreativeCatalogState catalog = this.Stage.Hud.InventoryTab.Creative;
        PlayerModalLayout layout = InventoryModalLayout.Compute(width, height, showCreativeCatalog: true);
        foreach (CreativeCatalogCategory category in Enum.GetValues<CreativeCatalogCategory>())
        {
            catalog.ActiveCategory = category;
            record[$"creative {category} {width}"] = this.Stage.Picture(this.Tab, width, height, null);
            Vector2 item = WindowRecordStage.Middle(CreativeCatalogLayout.GetGridSlotRect(in layout, 2));
            record[$"creative {category} over item {width}"] = this.Stage.Picture(this.Tab, width, height, item);
        }

        foreach (CreativeCatalogCategory category in (CreativeCatalogCategory[])[CreativeCatalogCategory.All,
            CreativeCatalogCategory.SurvivalInventory])
        {
            catalog.ActiveCategory = category;
            foreach ((string name, Vector2 point) in Points(in layout))
            {
                record[$"creative {category} over {name} {width}"] = this.Stage.Picture(this.Tab, width, height, point);
            }

            for (int tab = 0; tab < CreativeCatalogLayout.TabCount; tab++)
            {
                RectangleF rect = CreativeCatalogLayout.GetTabRect(in layout, tab, (int)category == tab);
                record[$"creative {category} over tab {tab} {width}"] =
                    this.Stage.Picture(this.Tab, width, height, WindowRecordStage.Middle(in rect));
            }

            record[$"creative {category} over destroy {width}"] =
                this.Stage.Picture(this.Tab, width, height, WindowRecordStage.Middle(CreativeCatalogLayout.GetDestroySlotRect(in layout)));
        }

        catalog.ActiveCategory = CreativeCatalogCategory.All;
        record[$"over search {width}"] =
            this.Stage.Picture(this.Tab, width, height, WindowRecordStage.Middle(CreativeCatalogLayout.GetSearchBoxRect(in layout)));
        record[$"over scroll bar {width}"] =
            this.Stage.Picture(this.Tab, width, height, WindowRecordStage.Middle(CreativeCatalogLayout.GetScrollbarTrackRect(in layout)));
        _ = catalog.GetFilteredItems(this.Stage.Items.Rules.ItemCatalog);
        catalog.ScrollRow = 3;
        record[$"scrolled {width}"] =
            this.Stage.Picture(this.Tab, width, height, WindowRecordStage.Middle(CreativeCatalogLayout.GetGridSlotRect(in layout, 12)));
        catalog.SearchInput.IsFocused = true;
        catalog.SearchInput.SetText("sword");
        record[$"searched {width}"] =
            this.Stage.Picture(this.Tab, width, height, WindowRecordStage.Middle(CreativeCatalogLayout.GetClearSearchRect(in layout)));
        catalog.SearchInput.SetText("nothing is called this");
        record[$"searched nothing {width}"] =
            this.Stage.Picture(this.Tab, width, height, WindowRecordStage.Middle(CreativeCatalogLayout.GetGridSlotRect(in layout, 0)));
        catalog.SearchInput.Clear();
        catalog.SearchInput.IsFocused = false;

        Vector2 over = WindowRecordStage.Middle(CreativeCatalogLayout.GetGridSlotRect(in layout, 20));
        catalog.CarriedItemId = (ushort)StarterGameCatalog.IronSword;
        catalog.CarriedQuantity = 1;
        record[$"carried catalogue one {width}"] = this.Stage.Picture(this.Tab, width, height, over);
        catalog.CarriedItemId = 1;
        catalog.CarriedQuantity = 64;
        record[$"carried catalogue stack {width}"] = this.Stage.Picture(this.Tab, width, height, over);
        this.Stage.Hud.InventoryTab.CarriedSlot = 9;
        record[$"carried both {width}"] = this.Stage.Picture(this.Tab, width, height, over);
        this.Stage.Hud.InventoryTab.CarriedSlot = -1;
        catalog.ClearCarried();
    }

    private static readonly Dictionary<string, string> s_frames = new(StringComparer.Ordinal)
    {
        ["creative BuildingAndStations 1280"] = "4 FAD02149A6197345",
        ["creative BuildingAndStations over item 1280"] = "7 547E2675C43FAA56",
        ["creative WeaponsAndTools 1280"] = "4 CF948002336E123B",
        ["creative WeaponsAndTools over item 1280"] = "8 0046FEABC4B0F44F",
        ["creative ArmorAndAccessories 1280"] = "4 FFD8207DC6979801",
        ["creative ArmorAndAccessories over item 1280"] = "8 5E15B7DAE9F36C90",
        ["creative MaterialsAndOres 1280"] = "4 6FE74F7DCC9E69D3",
        ["creative MaterialsAndOres over item 1280"] = "7 75FE49A8681527CA",
        ["creative FoodAndAlchemy 1280"] = "4 15F41D87EBDB102B",
        ["creative FoodAndAlchemy over item 1280"] = "8 4446B39C7CE38256",
        ["creative TomesAndSpecial 1280"] = "4 AAA6642DCD134CB4",
        ["creative TomesAndSpecial over item 1280"] = "8 20FDFEA63FB1ED60",
        ["creative All 1280"] = "4 A771613BF168AB94",
        ["creative All over item 1280"] = "8 95FC4CF687707F3D",
        ["creative SurvivalInventory 1280"] = "6 4915277C29942A74",
        ["creative SurvivalInventory over item 1280"] = "6 4915277C29942A74",
        ["creative All over bag item 1280"] = "8 11AF6DAA7B2AC327",
        ["creative All over favourite 1280"] = "7 9567FACBDFCC588B",
        ["creative All over hotbar item 1280"] = "8 D85AA0CB466879F5",
        ["creative All over empty cell 1280"] = "7 EBCA4C3A6802414A",
        ["creative All over worn item 1280"] = "8 657078AE524ABBC4",
        ["creative All over empty helmet 1280"] = "8 1AB840B61418772D",
        ["creative All over potentials 1280"] = "4 24B850EE5AA33AB1",
        ["creative All over skills 1280"] = "4 24B850EE5AA33AB1",
        ["creative All over sort 1280"] = "4 24B850EE5AA33AB1",
        ["creative All over quick stack 1280"] = "4 24B850EE5AA33AB1",
        ["creative All over figure 1280"] = "4 A771613BF168AB94",
        ["creative All over summary 1280"] = "8 BBBC66A38B7A6DB1",
        ["creative All over close 1280"] = "4 94BD460C7DC88C51",
        ["creative All over tab 0 1280"] = "6 6E1F4C4D998ED561",
        ["creative All over tab 1 1280"] = "6 84AC1635B051BFB6",
        ["creative All over tab 2 1280"] = "6 FF0B597995CA884B",
        ["creative All over tab 3 1280"] = "6 7543F2C39B9B6ADE",
        ["creative All over tab 4 1280"] = "6 E50E48FE72CC620E",
        ["creative All over tab 5 1280"] = "6 A4483E39701CE0A8",
        ["creative All over tab 6 1280"] = "6 532B85796F61D2AF",
        ["creative All over tab 7 1280"] = "6 393E21BF51064336",
        ["creative All over destroy 1280"] = "6 CC044DB94CFED224",
        ["creative SurvivalInventory over bag item 1280"] = "10 0CEF727F18E19DF7",
        ["creative SurvivalInventory over favourite 1280"] = "10 AD7822DCD88D30F2",
        ["creative SurvivalInventory over hotbar item 1280"] = "10 0F5374D71B6BE34B",
        ["creative SurvivalInventory over empty cell 1280"] = "6 F51968F2424754C1",
        ["creative SurvivalInventory over worn item 1280"] = "10 D66C26E00BD9F79D",
        ["creative SurvivalInventory over empty helmet 1280"] = "6 A6FC6F5D4DF32544",
        ["creative SurvivalInventory over potentials 1280"] = "8 2693FEA737C55E8A",
        ["creative SurvivalInventory over skills 1280"] = "8 046B02555D333495",
        ["creative SurvivalInventory over sort 1280"] = "8 3B8EAA11F0BC987A",
        ["creative SurvivalInventory over quick stack 1280"] = "8 C5ABE60405D4E64A",
        ["creative SurvivalInventory over figure 1280"] = "6 4915277C29942A74",
        ["creative SurvivalInventory over summary 1280"] = "6 4915277C29942A74",
        ["creative SurvivalInventory over close 1280"] = "6 6219D63BA6094333",
        ["creative SurvivalInventory over tab 0 1280"] = "8 7DB8CC148F971EBF",
        ["creative SurvivalInventory over tab 1 1280"] = "8 94090ED2B6EFB0E0",
        ["creative SurvivalInventory over tab 2 1280"] = "8 12F737932B656F3A",
        ["creative SurvivalInventory over tab 3 1280"] = "8 3CBD1DD23D123305",
        ["creative SurvivalInventory over tab 4 1280"] = "8 0546DC93A3AEDD2A",
        ["creative SurvivalInventory over tab 5 1280"] = "8 BCE5B7B01268BFC3",
        ["creative SurvivalInventory over tab 6 1280"] = "8 515E8043AA46C535",
        ["creative SurvivalInventory over tab 7 1280"] = "8 1786F88B13237CF0",
        ["creative SurvivalInventory over destroy 1280"] = "8 5CD0335CB87C3ACC",
        ["over search 1280"] = "4 24B850EE5AA33AB1",
        ["over scroll bar 1280"] = "4 F64CC7AC4CCD21D4",
        ["scrolled 1280"] = "7 CBD93D7440E8E948",
        ["searched 1280"] = "5 B139388F5E950CD8",
        ["searched nothing 1280"] = "5 D9343A941F2139E4",
        ["carried catalogue one 1280"] = "5 6509E04BB3B8372F",
        ["carried catalogue stack 1280"] = "6 58757F1380285451",
        ["carried both 1280"] = "5 6509E04BB3B8372F",
        ["creative BuildingAndStations 1920"] = "4 4E6B1040E9A91B02",
        ["creative BuildingAndStations over item 1920"] = "7 DFCFA4895261ACF2",
        ["creative WeaponsAndTools 1920"] = "4 3B7EA5611E51A6CF",
        ["creative WeaponsAndTools over item 1920"] = "8 C2DA8DA5D92D09F2",
        ["creative ArmorAndAccessories 1920"] = "4 AD97D5A095B00AB3",
        ["creative ArmorAndAccessories over item 1920"] = "8 DC0691CF09C6239C",
        ["creative MaterialsAndOres 1920"] = "4 7FF584109104980D",
        ["creative MaterialsAndOres over item 1920"] = "7 3CE5B3BF4EDABB39",
        ["creative FoodAndAlchemy 1920"] = "4 D3AB48D8B1632DCE",
        ["creative FoodAndAlchemy over item 1920"] = "8 03BDE1AB5920FEC4",
        ["creative TomesAndSpecial 1920"] = "4 4CA7AB7E3B4962A4",
        ["creative TomesAndSpecial over item 1920"] = "8 1865954301E92EA5",
        ["creative All 1920"] = "4 DA1142F147A8A770",
        ["creative All over item 1920"] = "8 C159ABB83D3DE4FC",
        ["creative SurvivalInventory 1920"] = "6 44B933B78B8C866D",
        ["creative SurvivalInventory over item 1920"] = "6 44B933B78B8C866D",
        ["creative All over bag item 1920"] = "8 C06954B0A64AC97A",
        ["creative All over favourite 1920"] = "7 477FA053EB31817E",
        ["creative All over hotbar item 1920"] = "8 9DBBC635D771496D",
        ["creative All over empty cell 1920"] = "7 8E34DD7F902E41D8",
        ["creative All over worn item 1920"] = "8 84A590A333244328",
        ["creative All over empty helmet 1920"] = "8 0D6F41FFDB9C5D03",
        ["creative All over potentials 1920"] = "4 8BEAEBCA910842B4",
        ["creative All over skills 1920"] = "4 8BEAEBCA910842B4",
        ["creative All over sort 1920"] = "4 8BEAEBCA910842B4",
        ["creative All over quick stack 1920"] = "4 8BEAEBCA910842B4",
        ["creative All over figure 1920"] = "4 DA1142F147A8A770",
        ["creative All over summary 1920"] = "8 39DB51E13B26206D",
        ["creative All over close 1920"] = "4 C0A06C5B419C1475",
        ["creative All over tab 0 1920"] = "6 493178F1650C3008",
        ["creative All over tab 1 1920"] = "6 1FC21BE2BBA519D9",
        ["creative All over tab 2 1920"] = "6 C1C3F811A35AAD36",
        ["creative All over tab 3 1920"] = "6 95E65EA361E885A5",
        ["creative All over tab 4 1920"] = "6 4856B45382D725A0",
        ["creative All over tab 5 1920"] = "6 E8698A95E915DBCE",
        ["creative All over tab 6 1920"] = "6 68362A8F888F521C",
        ["creative All over tab 7 1920"] = "6 82AC429FDD388CF1",
        ["creative All over destroy 1920"] = "6 CE4F17328F43AC7C",
        ["creative SurvivalInventory over bag item 1920"] = "10 B58A1EFF0BD59420",
        ["creative SurvivalInventory over favourite 1920"] = "10 354584CC95402EB2",
        ["creative SurvivalInventory over hotbar item 1920"] = "10 E7F17F22985FBD3B",
        ["creative SurvivalInventory over empty cell 1920"] = "6 93C5F4F57EFC73C8",
        ["creative SurvivalInventory over worn item 1920"] = "10 DCF658344B59DC6F",
        ["creative SurvivalInventory over empty helmet 1920"] = "6 BBAC287F59DFFD15",
        ["creative SurvivalInventory over potentials 1920"] = "8 7E1195BEDF8B374D",
        ["creative SurvivalInventory over skills 1920"] = "8 643C179D8ED4C28C",
        ["creative SurvivalInventory over sort 1920"] = "8 D3ABBB1080F1E9AE",
        ["creative SurvivalInventory over quick stack 1920"] = "8 99876BE8E219FD0E",
        ["creative SurvivalInventory over figure 1920"] = "6 44B933B78B8C866D",
        ["creative SurvivalInventory over summary 1920"] = "6 44B933B78B8C866D",
        ["creative SurvivalInventory over close 1920"] = "6 B2B7D87A34F28CF8",
        ["creative SurvivalInventory over tab 0 1920"] = "8 F0975E0FB771A7E7",
        ["creative SurvivalInventory over tab 1 1920"] = "8 193750E3C77E3AD3",
        ["creative SurvivalInventory over tab 2 1920"] = "8 CAD9223187F29EB3",
        ["creative SurvivalInventory over tab 3 1920"] = "8 C6FD552743ED22C9",
        ["creative SurvivalInventory over tab 4 1920"] = "8 5325AC1B498E8718",
        ["creative SurvivalInventory over tab 5 1920"] = "8 DEDB8F16ACCE2C07",
        ["creative SurvivalInventory over tab 6 1920"] = "8 B70BEF7D3DA4895A",
        ["creative SurvivalInventory over tab 7 1920"] = "8 B65F9DE9A3EF02CD",
        ["creative SurvivalInventory over destroy 1920"] = "8 C601CBCE9760D79B",
        ["over search 1920"] = "4 8BEAEBCA910842B4",
        ["over scroll bar 1920"] = "4 F430567949329D76",
        ["scrolled 1920"] = "7 CC7AFCA407A7DC69",
        ["searched 1920"] = "5 D4C2DB9EDC8131AB",
        ["searched nothing 1920"] = "5 0D6717A6D68DA615",
        ["carried catalogue one 1920"] = "5 74A5AAF7EDC49788",
        ["carried catalogue stack 1920"] = "6 F9B78D9DFB489A07",
        ["carried both 1920"] = "5 74A5AAF7EDC49788",
    };
}
