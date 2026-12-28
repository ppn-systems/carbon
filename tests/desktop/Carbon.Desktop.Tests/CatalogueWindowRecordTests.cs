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
        ["creative FoodAndAlchemy 1280"] = "4 B9FC57FFA65D9BDF",
        ["creative FoodAndAlchemy over item 1280"] = "8 8EF366ACECB845CE",
        ["creative TomesAndSpecial 1280"] = "4 AAA6642DCD134CB4",
        ["creative TomesAndSpecial over item 1280"] = "8 20FDFEA63FB1ED60",
        ["creative All 1280"] = "4 C2CFD928424EEA5F",
        ["creative All over item 1280"] = "8 22791217E0A5EC83",
        ["creative SurvivalInventory 1280"] = "6 4915277C29942A74",
        ["creative SurvivalInventory over item 1280"] = "6 4915277C29942A74",
        ["creative All over bag item 1280"] = "8 BB384DDD6E8AD4DC",
        ["creative All over favourite 1280"] = "7 F0398A4B2DD3E485",
        ["creative All over hotbar item 1280"] = "8 088C9A1CD49B98E0",
        ["creative All over empty cell 1280"] = "7 CCB47334EE9DF3F1",
        ["creative All over worn item 1280"] = "8 EE83A72366459120",
        ["creative All over empty helmet 1280"] = "8 AAA3F896631B1ADA",
        ["creative All over potentials 1280"] = "4 61F23F1476F7E042",
        ["creative All over skills 1280"] = "4 61F23F1476F7E042",
        ["creative All over sort 1280"] = "4 61F23F1476F7E042",
        ["creative All over quick stack 1280"] = "4 61F23F1476F7E042",
        ["creative All over figure 1280"] = "4 C2CFD928424EEA5F",
        ["creative All over summary 1280"] = "8 42F7B82373063B3B",
        ["creative All over close 1280"] = "4 ABCF41AC93E95300",
        ["creative All over tab 0 1280"] = "6 9610DC0141FD1BE5",
        ["creative All over tab 1 1280"] = "6 931A3F8396DAD4C0",
        ["creative All over tab 2 1280"] = "6 0CE1DB90976A6FB8",
        ["creative All over tab 3 1280"] = "6 FDE4CE87579E3AD0",
        ["creative All over tab 4 1280"] = "6 AD14EA296EFA7769",
        ["creative All over tab 5 1280"] = "6 BC4AAD425FD1259F",
        ["creative All over tab 6 1280"] = "6 5CB7BA921502422F",
        ["creative All over tab 7 1280"] = "6 0012E24CE3B2F0AB",
        ["creative All over destroy 1280"] = "6 122966803CE712FA",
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
        ["over search 1280"] = "4 61F23F1476F7E042",
        ["over scroll bar 1280"] = "4 51921E8EBCFCE90F",
        ["scrolled 1280"] = "7 50F58C9CBACBE2DE",
        ["searched 1280"] = "5 B139388F5E950CD8",
        ["searched nothing 1280"] = "5 D9343A941F2139E4",
        ["carried catalogue one 1280"] = "5 9B81CD335BBBBE17",
        ["carried catalogue stack 1280"] = "6 F7FA4C6142572D46",
        ["carried both 1280"] = "5 9B81CD335BBBBE17",
        ["creative BuildingAndStations 1920"] = "4 4E6B1040E9A91B02",
        ["creative BuildingAndStations over item 1920"] = "7 DFCFA4895261ACF2",
        ["creative WeaponsAndTools 1920"] = "4 3B7EA5611E51A6CF",
        ["creative WeaponsAndTools over item 1920"] = "8 C2DA8DA5D92D09F2",
        ["creative ArmorAndAccessories 1920"] = "4 AD97D5A095B00AB3",
        ["creative ArmorAndAccessories over item 1920"] = "8 DC0691CF09C6239C",
        ["creative MaterialsAndOres 1920"] = "4 7FF584109104980D",
        ["creative MaterialsAndOres over item 1920"] = "7 3CE5B3BF4EDABB39",
        ["creative FoodAndAlchemy 1920"] = "4 A7CE2903CBFE1DC9",
        ["creative FoodAndAlchemy over item 1920"] = "8 E4DA72DA654209B4",
        ["creative TomesAndSpecial 1920"] = "4 4CA7AB7E3B4962A4",
        ["creative TomesAndSpecial over item 1920"] = "8 1865954301E92EA5",
        ["creative All 1920"] = "4 6DA26EE80374534E",
        ["creative All over item 1920"] = "8 B47A363E319C965E",
        ["creative SurvivalInventory 1920"] = "6 44B933B78B8C866D",
        ["creative SurvivalInventory over item 1920"] = "6 44B933B78B8C866D",
        ["creative All over bag item 1920"] = "8 DADF64D45A4944B2",
        ["creative All over favourite 1920"] = "7 0DE3F3007BF38C2A",
        ["creative All over hotbar item 1920"] = "8 DDDFDB814D510DAD",
        ["creative All over empty cell 1920"] = "7 7EDA6D442D64A325",
        ["creative All over worn item 1920"] = "8 76024A04D9C3A0B8",
        ["creative All over empty helmet 1920"] = "8 0E3CA26AA17707D1",
        ["creative All over potentials 1920"] = "4 00D5C53635F5A969",
        ["creative All over skills 1920"] = "4 00D5C53635F5A969",
        ["creative All over sort 1920"] = "4 00D5C53635F5A969",
        ["creative All over quick stack 1920"] = "4 00D5C53635F5A969",
        ["creative All over figure 1920"] = "4 6DA26EE80374534E",
        ["creative All over summary 1920"] = "8 1F667E7E13535A11",
        ["creative All over close 1920"] = "4 59070230FE4A3E0E",
        ["creative All over tab 0 1920"] = "6 DD66B8817FFC055B",
        ["creative All over tab 1 1920"] = "6 34AC9F734629611F",
        ["creative All over tab 2 1920"] = "6 4437F12198665F7A",
        ["creative All over tab 3 1920"] = "6 AF3F1F98895163D0",
        ["creative All over tab 4 1920"] = "6 46BFD841B8FA0C64",
        ["creative All over tab 5 1920"] = "6 D99CAD16D8FFB8CF",
        ["creative All over tab 6 1920"] = "6 9B066290DEA02F7F",
        ["creative All over tab 7 1920"] = "6 6CF6BB085CBCEAA9",
        ["creative All over destroy 1920"] = "6 6A53D3AE49494500",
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
        ["over search 1920"] = "4 00D5C53635F5A969",
        ["over scroll bar 1920"] = "4 2B91DA7F7C9B8F71",
        ["scrolled 1920"] = "7 0C24846C8BC48D69",
        ["searched 1920"] = "5 D4C2DB9EDC8131AB",
        ["searched nothing 1920"] = "5 0D6717A6D68DA615",
        ["carried catalogue one 1920"] = "5 483613EF18190DD4",
        ["carried catalogue stack 1920"] = "6 425BBCA99B036205",
        ["carried both 1920"] = "5 483613EF18190DD4",
    };
}
