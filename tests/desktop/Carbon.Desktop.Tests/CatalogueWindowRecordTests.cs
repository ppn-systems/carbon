// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Collections.Generic;
using System.Numerics;
using Carbon.App.Hud.Common.Frames;
using Carbon.App.Hud.Inventory;
using Carbon.App.Hud.Inventory.Catalog;
using Carbon.Graphics.Batching.Common;
using Carbon.Items.Catalog;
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
        ["creative ArmorAndAccessories 1280"] = "4 1BE8D415AD0A0FA7",
        ["creative ArmorAndAccessories over item 1280"] = "8 0399ECEA5089DE28",
        ["creative MaterialsAndOres 1280"] = "4 1E5E7D77C3E43A34",
        ["creative MaterialsAndOres over item 1280"] = "7 F58133F784C1B915",
        ["creative FoodAndAlchemy 1280"] = "4 C284030ED87E181C",
        ["creative FoodAndAlchemy over item 1280"] = "8 525CE81D90E92ED5",
        ["creative TomesAndSpecial 1280"] = "4 AAA6642DCD134CB4",
        ["creative TomesAndSpecial over item 1280"] = "8 20FDFEA63FB1ED60",
        ["creative All 1280"] = "4 F17634CC4A328D2A",
        ["creative All over item 1280"] = "8 E4D033F6D9DA8352",
        ["creative SurvivalInventory 1280"] = "6 A2219F0CC31516FD",
        ["creative SurvivalInventory over item 1280"] = "6 A2219F0CC31516FD",
        ["creative All over bag item 1280"] = "8 18D252B904048630",
        ["creative All over favourite 1280"] = "7 F0CAA3990F5E0A89",
        ["creative All over hotbar item 1280"] = "8 B534411CCFC8BAF2",
        ["creative All over empty cell 1280"] = "7 DBE95454264FC59F",
        ["creative All over worn item 1280"] = "8 80AB5D01B559B226",
        ["creative All over empty helmet 1280"] = "8 22A27B44466D108F",
        ["creative All over potentials 1280"] = "4 12D4156E86C38160",
        ["creative All over skills 1280"] = "4 12D4156E86C38160",
        ["creative All over sort 1280"] = "4 12D4156E86C38160",
        ["creative All over quick stack 1280"] = "4 12D4156E86C38160",
        ["creative All over figure 1280"] = "4 F17634CC4A328D2A",
        ["creative All over summary 1280"] = "8 47BD8A690640799B",
        ["creative All over close 1280"] = "4 13FD6395C58B9C84",
        ["creative All over tab 0 1280"] = "6 B66DF91CF82D04C8",
        ["creative All over tab 1 1280"] = "6 998BA4091961C2BC",
        ["creative All over tab 2 1280"] = "6 7B079B335545211F",
        ["creative All over tab 3 1280"] = "6 873E518E1BC62720",
        ["creative All over tab 4 1280"] = "6 07F224C3101AE1F5",
        ["creative All over tab 5 1280"] = "6 3136E8F36E853457",
        ["creative All over tab 6 1280"] = "6 DABE5F89D24546E9",
        ["creative All over tab 7 1280"] = "6 69EF25C9A1759FD3",
        ["creative All over destroy 1280"] = "6 37B9D1F95AA828E8",
        ["creative SurvivalInventory over bag item 1280"] = "10 9B811B5D7C943AE0",
        ["creative SurvivalInventory over favourite 1280"] = "10 A38DE7AA76905E65",
        ["creative SurvivalInventory over hotbar item 1280"] = "10 2665378A02D8A7CC",
        ["creative SurvivalInventory over empty cell 1280"] = "6 75FCC077C1BD67E6",
        ["creative SurvivalInventory over worn item 1280"] = "10 8769BFEBA8CED33E",
        ["creative SurvivalInventory over empty helmet 1280"] = "6 6F61B9D0802D2D02",
        ["creative SurvivalInventory over potentials 1280"] = "8 204FCB3D80B23ABA",
        ["creative SurvivalInventory over skills 1280"] = "8 16B01836F4E445C6",
        ["creative SurvivalInventory over sort 1280"] = "8 446ECB1765584D6A",
        ["creative SurvivalInventory over quick stack 1280"] = "8 AFCBEB77FB23E904",
        ["creative SurvivalInventory over figure 1280"] = "6 A2219F0CC31516FD",
        ["creative SurvivalInventory over summary 1280"] = "6 A2219F0CC31516FD",
        ["creative SurvivalInventory over close 1280"] = "6 8454AD70E12D37C7",
        ["creative SurvivalInventory over tab 0 1280"] = "8 48915D5B23D98E1A",
        ["creative SurvivalInventory over tab 1 1280"] = "8 BA28F8C5329E06FE",
        ["creative SurvivalInventory over tab 2 1280"] = "8 8266BBA9E3EE35CA",
        ["creative SurvivalInventory over tab 3 1280"] = "8 C3C194CF4D024058",
        ["creative SurvivalInventory over tab 4 1280"] = "8 7B1A9B9DEFACF61E",
        ["creative SurvivalInventory over tab 5 1280"] = "8 FFB1C04BFE319130",
        ["creative SurvivalInventory over tab 6 1280"] = "8 9E0E2ACEDC3663DC",
        ["creative SurvivalInventory over tab 7 1280"] = "8 1723D575D24DDB7F",
        ["creative SurvivalInventory over destroy 1280"] = "8 B440474F9C364BCD",
        ["over search 1280"] = "4 12D4156E86C38160",
        ["over scroll bar 1280"] = "4 7888E0F84AE2605C",
        ["scrolled 1280"] = "7 96E822F21E5B49C2",
        ["searched 1280"] = "5 B139388F5E950CD8",
        ["searched nothing 1280"] = "5 D9343A941F2139E4",
        ["carried catalogue one 1280"] = "5 DFC2458CA0363E59",
        ["carried catalogue stack 1280"] = "6 536DFB967A0D43B1",
        ["carried both 1280"] = "5 DFC2458CA0363E59",
        ["creative BuildingAndStations 1920"] = "4 4E6B1040E9A91B02",
        ["creative BuildingAndStations over item 1920"] = "7 DFCFA4895261ACF2",
        ["creative WeaponsAndTools 1920"] = "4 3B7EA5611E51A6CF",
        ["creative WeaponsAndTools over item 1920"] = "8 C2DA8DA5D92D09F2",
        ["creative ArmorAndAccessories 1920"] = "4 D274426ED65747DE",
        ["creative ArmorAndAccessories over item 1920"] = "8 7ACBD79FF17AD1CA",
        ["creative MaterialsAndOres 1920"] = "4 140A1C1CBF8B627D",
        ["creative MaterialsAndOres over item 1920"] = "7 A9205C993B3F28BB",
        ["creative FoodAndAlchemy 1920"] = "4 960F291F592640B2",
        ["creative FoodAndAlchemy over item 1920"] = "8 A2EB3D94F3D6F57E",
        ["creative TomesAndSpecial 1920"] = "4 4CA7AB7E3B4962A4",
        ["creative TomesAndSpecial over item 1920"] = "8 1865954301E92EA5",
        ["creative All 1920"] = "4 0675208BA3F39072",
        ["creative All over item 1920"] = "8 A2DB82EA6F59D6D3",
        ["creative SurvivalInventory 1920"] = "6 F527A3DFF42A1D55",
        ["creative SurvivalInventory over item 1920"] = "6 F527A3DFF42A1D55",
        ["creative All over bag item 1920"] = "8 5B7C0313B8C552C2",
        ["creative All over favourite 1920"] = "7 B5143E6035BA282C",
        ["creative All over hotbar item 1920"] = "8 EDE50B2B1DA876CD",
        ["creative All over empty cell 1920"] = "7 0096211FEEC9E392",
        ["creative All over worn item 1920"] = "8 59AF7AF0B727D4A0",
        ["creative All over empty helmet 1920"] = "8 27BA031767BF4C35",
        ["creative All over potentials 1920"] = "4 F65CD7822414F23F",
        ["creative All over skills 1920"] = "4 F65CD7822414F23F",
        ["creative All over sort 1920"] = "4 F65CD7822414F23F",
        ["creative All over quick stack 1920"] = "4 F65CD7822414F23F",
        ["creative All over figure 1920"] = "4 0675208BA3F39072",
        ["creative All over summary 1920"] = "8 B7ADF00D9531077C",
        ["creative All over close 1920"] = "4 977AD4E4F338706B",
        ["creative All over tab 0 1920"] = "6 05868C85868EA532",
        ["creative All over tab 1 1920"] = "6 88FAC199F00E4269",
        ["creative All over tab 2 1920"] = "6 AD66C024311552AC",
        ["creative All over tab 3 1920"] = "6 34C04E044DEFAD57",
        ["creative All over tab 4 1920"] = "6 0573B780F91A6DB5",
        ["creative All over tab 5 1920"] = "6 083F11799ACCEF33",
        ["creative All over tab 6 1920"] = "6 26B896D554DF00B7",
        ["creative All over tab 7 1920"] = "6 26278F37E2CA2D84",
        ["creative All over destroy 1920"] = "6 57DE72BC9CC161FF",
        ["creative SurvivalInventory over bag item 1920"] = "10 8D78D197ED2CA354",
        ["creative SurvivalInventory over favourite 1920"] = "10 7CAFB88B14E49701",
        ["creative SurvivalInventory over hotbar item 1920"] = "10 780F952ECD82A1E1",
        ["creative SurvivalInventory over empty cell 1920"] = "6 56B058947C7A0F6B",
        ["creative SurvivalInventory over worn item 1920"] = "10 09285EA69E809A3E",
        ["creative SurvivalInventory over empty helmet 1920"] = "6 BACC5D7A04CC1E9B",
        ["creative SurvivalInventory over potentials 1920"] = "8 967F0A47D133DC7D",
        ["creative SurvivalInventory over skills 1920"] = "8 5FFE50A6AF81B3C7",
        ["creative SurvivalInventory over sort 1920"] = "8 F8D09A34553C7D19",
        ["creative SurvivalInventory over quick stack 1920"] = "8 3D40E17DA99DE280",
        ["creative SurvivalInventory over figure 1920"] = "6 F527A3DFF42A1D55",
        ["creative SurvivalInventory over summary 1920"] = "6 F527A3DFF42A1D55",
        ["creative SurvivalInventory over close 1920"] = "6 AAAD4BEB67E9FAC0",
        ["creative SurvivalInventory over tab 0 1920"] = "8 589E7EF88263B526",
        ["creative SurvivalInventory over tab 1 1920"] = "8 5CF25382968D2822",
        ["creative SurvivalInventory over tab 2 1920"] = "8 95A4E0846B12454B",
        ["creative SurvivalInventory over tab 3 1920"] = "8 55C186AD96ED3B62",
        ["creative SurvivalInventory over tab 4 1920"] = "8 3942FDF7D7AEB3D7",
        ["creative SurvivalInventory over tab 5 1920"] = "8 BC7BAE090A59385F",
        ["creative SurvivalInventory over tab 6 1920"] = "8 89107B3685FFD809",
        ["creative SurvivalInventory over tab 7 1920"] = "8 A1F15237887881C2",
        ["creative SurvivalInventory over destroy 1920"] = "8 7D72CBD4A90D26A2",
        ["over search 1920"] = "4 F65CD7822414F23F",
        ["over scroll bar 1920"] = "4 8F70848D90D48326",
        ["scrolled 1920"] = "7 F17EE7EDEF7BAC21",
        ["searched 1920"] = "5 D4C2DB9EDC8131AB",
        ["searched nothing 1920"] = "5 0D6717A6D68DA615",
        ["carried catalogue one 1920"] = "5 DA4D79CBBF1B53FD",
        ["carried catalogue stack 1920"] = "6 8865E07BA785530E",
        ["carried both 1920"] = "5 DA4D79CBBF1B53FD",
    };
}
