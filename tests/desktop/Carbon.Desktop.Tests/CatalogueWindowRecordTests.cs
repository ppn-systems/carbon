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
        ["creative BuildingAndStations 1280"] = "4 C16764D7EB548C7B",
        ["creative BuildingAndStations over item 1280"] = "7 52315A4BF4EACFF4",
        ["creative WeaponsAndTools 1280"] = "4 32DAF237B7A1ABB8",
        ["creative WeaponsAndTools over item 1280"] = "8 5C2F8A148FF757FF",
        ["creative ArmorAndAccessories 1280"] = "4 7F1C47C2B6082888",
        ["creative ArmorAndAccessories over item 1280"] = "8 8FC27F55197CF7D5",
        ["creative MaterialsAndOres 1280"] = "4 8B9D027C3D234C7F",
        ["creative MaterialsAndOres over item 1280"] = "7 F612422CF293065C",
        ["creative FoodAndAlchemy 1280"] = "4 E707B7164C2124C7",
        ["creative FoodAndAlchemy over item 1280"] = "8 DA8C15FB39510C45",
        ["creative TomesAndSpecial 1280"] = "4 24E6E6034439A1D8",
        ["creative TomesAndSpecial over item 1280"] = "8 F37DBC2D7C6B7207",
        ["creative All 1280"] = "4 94953AD182750C7B",
        ["creative All over item 1280"] = "8 C17685E1BA36DF18",
        ["creative SurvivalInventory 1280"] = "6 AFBE2C99F09EDAAA",
        ["creative SurvivalInventory over item 1280"] = "6 AFBE2C99F09EDAAA",
        ["creative All over bag item 1280"] = "8 5D7C6FE10A1D7A62",
        ["creative All over favourite 1280"] = "7 D6F6BCF205DCFE13",
        ["creative All over hotbar item 1280"] = "8 C915F60C1D6F837A",
        ["creative All over empty cell 1280"] = "7 E318F6794ECC0E4F",
        ["creative All over worn item 1280"] = "8 2BDF41BACF7108B2",
        ["creative All over empty helmet 1280"] = "8 0A1BFF256F1C4BFE",
        ["creative All over potentials 1280"] = "8 C10DA3DD81C889B8",
        ["creative All over skills 1280"] = "8 B9B50F1E07023993",
        ["creative All over sort 1280"] = "4 E49987448C76093E",
        ["creative All over quick stack 1280"] = "4 E49987448C76093E",
        ["creative All over figure 1280"] = "4 94953AD182750C7B",
        ["creative All over summary 1280"] = "8 FFCB12F9A33E3001",
        ["creative All over close 1280"] = "4 8206508BC4E97A10",
        ["creative All over tab 0 1280"] = "6 969EE337D4218E00",
        ["creative All over tab 1 1280"] = "6 DC6D36F4CE0D4ACE",
        ["creative All over tab 2 1280"] = "6 3C7A6C717C82CEF9",
        ["creative All over tab 3 1280"] = "6 4469D687C6A62065",
        ["creative All over tab 4 1280"] = "6 145A2FEC4CB3FC6F",
        ["creative All over tab 5 1280"] = "6 694E63C993931F4A",
        ["creative All over tab 6 1280"] = "6 26C354E9E0736973",
        ["creative All over tab 7 1280"] = "6 1C7B1379FADCECDE",
        ["creative All over destroy 1280"] = "6 E81B9C9FA3C1EACD",
        ["creative SurvivalInventory over bag item 1280"] = "10 AD6D7F6220E3B407",
        ["creative SurvivalInventory over favourite 1280"] = "10 FBD4B049A9D4C2C5",
        ["creative SurvivalInventory over hotbar item 1280"] = "10 DE349F01942BA9AF",
        ["creative SurvivalInventory over empty cell 1280"] = "6 A451DE20A3B8ECC4",
        ["creative SurvivalInventory over worn item 1280"] = "10 49F129CF6B689803",
        ["creative SurvivalInventory over empty helmet 1280"] = "6 08AB5AADDD873BFB",
        ["creative SurvivalInventory over potentials 1280"] = "6 9E7BE73EC30CE2D4",
        ["creative SurvivalInventory over skills 1280"] = "6 7E2DAF1BF292C406",
        ["creative SurvivalInventory over sort 1280"] = "6 45073EBAF0C5B2F2",
        ["creative SurvivalInventory over quick stack 1280"] = "6 F5273BB04DC8C742",
        ["creative SurvivalInventory over figure 1280"] = "6 AFBE2C99F09EDAAA",
        ["creative SurvivalInventory over summary 1280"] = "6 AFBE2C99F09EDAAA",
        ["creative SurvivalInventory over close 1280"] = "6 7983C5536C5F65D2",
        ["creative SurvivalInventory over tab 0 1280"] = "8 38DA98ACB37F25FE",
        ["creative SurvivalInventory over tab 1 1280"] = "8 374538706FB6ACAF",
        ["creative SurvivalInventory over tab 2 1280"] = "8 5A3684CC3AA4D90D",
        ["creative SurvivalInventory over tab 3 1280"] = "8 D85021BEFC6EA3C2",
        ["creative SurvivalInventory over tab 4 1280"] = "8 BC24C448002BB5CA",
        ["creative SurvivalInventory over tab 5 1280"] = "8 54017A9D891C5523",
        ["creative SurvivalInventory over tab 6 1280"] = "8 F6B48EDEF21D1AE4",
        ["creative SurvivalInventory over tab 7 1280"] = "8 B1F7766C3F001AE8",
        ["creative SurvivalInventory over destroy 1280"] = "8 8810A82A7FAE30C8",
        ["over search 1280"] = "4 E49987448C76093E",
        ["over scroll bar 1280"] = "4 34BF101D5B196506",
        ["scrolled 1280"] = "7 7D887379066D1FDC",
        ["searched 1280"] = "5 1D991356EA1E11D6",
        ["searched nothing 1280"] = "5 30C7513CA9353EE4",
        ["carried catalogue one 1280"] = "5 DFDA8CBEDC0BB669",
        ["carried catalogue stack 1280"] = "6 91C22C3EACBDD257",
        ["carried both 1280"] = "5 DFDA8CBEDC0BB669",
        ["creative BuildingAndStations 1920"] = "4 2BD4E5D51CCD6CC4",
        ["creative BuildingAndStations over item 1920"] = "7 3A5B06E17EB3C72B",
        ["creative WeaponsAndTools 1920"] = "4 A729AB92D2F618A3",
        ["creative WeaponsAndTools over item 1920"] = "8 B2EBAFBF43C3CA4E",
        ["creative ArmorAndAccessories 1920"] = "4 4888B53B2DAD0343",
        ["creative ArmorAndAccessories over item 1920"] = "8 17A04A4B3D2D2509",
        ["creative MaterialsAndOres 1920"] = "4 35D34933C33A4901",
        ["creative MaterialsAndOres over item 1920"] = "7 252B8BE3FAA317B8",
        ["creative FoodAndAlchemy 1920"] = "4 BC1617E50EFCC65F",
        ["creative FoodAndAlchemy over item 1920"] = "8 620FE9A66529106C",
        ["creative TomesAndSpecial 1920"] = "4 23773A72370793CE",
        ["creative TomesAndSpecial over item 1920"] = "8 3EED8BB19C21A67E",
        ["creative All 1920"] = "4 D593FC0F5D50523A",
        ["creative All over item 1920"] = "8 06C765D4BC0759CF",
        ["creative SurvivalInventory 1920"] = "6 7F94632C9C77B307",
        ["creative SurvivalInventory over item 1920"] = "6 7F94632C9C77B307",
        ["creative All over bag item 1920"] = "8 B0469FA538A8F98C",
        ["creative All over favourite 1920"] = "7 09271E9875B047CC",
        ["creative All over hotbar item 1920"] = "8 4D8B0E70E5590459",
        ["creative All over empty cell 1920"] = "7 24B725DBCB2E87D0",
        ["creative All over worn item 1920"] = "8 A5C28AA641C8DF3D",
        ["creative All over empty helmet 1920"] = "8 E60F0E5363CD0778",
        ["creative All over potentials 1920"] = "8 0B7F3790AD0826E6",
        ["creative All over skills 1920"] = "8 C6511617C29C70E4",
        ["creative All over sort 1920"] = "4 7E112188784E78B9",
        ["creative All over quick stack 1920"] = "4 7E112188784E78B9",
        ["creative All over figure 1920"] = "4 D593FC0F5D50523A",
        ["creative All over summary 1920"] = "8 631A683719A07CD6",
        ["creative All over close 1920"] = "4 18BBD9475960FD1C",
        ["creative All over tab 0 1920"] = "6 45777EEB9EA14E43",
        ["creative All over tab 1 1920"] = "6 A052EB60F12311A4",
        ["creative All over tab 2 1920"] = "6 288F62D57FF83812",
        ["creative All over tab 3 1920"] = "6 C80A716C351C9DC2",
        ["creative All over tab 4 1920"] = "6 862918FEB78E40F8",
        ["creative All over tab 5 1920"] = "6 79F14239C8ED0129",
        ["creative All over tab 6 1920"] = "6 7743FAC7928F16E3",
        ["creative All over tab 7 1920"] = "6 08C912B65E0AD95D",
        ["creative All over destroy 1920"] = "6 3D59AB6C36F04186",
        ["creative SurvivalInventory over bag item 1920"] = "10 7BF02C9F0DBB9E6B",
        ["creative SurvivalInventory over favourite 1920"] = "10 CA8A60AC1F98F053",
        ["creative SurvivalInventory over hotbar item 1920"] = "10 AADD3276D84C04AC",
        ["creative SurvivalInventory over empty cell 1920"] = "6 59E5986924E5D6E3",
        ["creative SurvivalInventory over worn item 1920"] = "10 69D117BF09CF1C8F",
        ["creative SurvivalInventory over empty helmet 1920"] = "6 C9E3893D42DF8FB5",
        ["creative SurvivalInventory over potentials 1920"] = "6 6CD2CF355E31A96C",
        ["creative SurvivalInventory over skills 1920"] = "6 6FF718C3E9140542",
        ["creative SurvivalInventory over sort 1920"] = "6 746441A6B20FCCE1",
        ["creative SurvivalInventory over quick stack 1920"] = "6 250014937B9120D6",
        ["creative SurvivalInventory over figure 1920"] = "6 7F94632C9C77B307",
        ["creative SurvivalInventory over summary 1920"] = "6 7F94632C9C77B307",
        ["creative SurvivalInventory over close 1920"] = "6 4D961C01246C1279",
        ["creative SurvivalInventory over tab 0 1920"] = "8 3E42E8E08083A649",
        ["creative SurvivalInventory over tab 1 1920"] = "8 107564A004530AC4",
        ["creative SurvivalInventory over tab 2 1920"] = "8 7CD1219DA00B145A",
        ["creative SurvivalInventory over tab 3 1920"] = "8 A91AB04B7468B0F3",
        ["creative SurvivalInventory over tab 4 1920"] = "8 830D84DC67A603C5",
        ["creative SurvivalInventory over tab 5 1920"] = "8 ADDE9133B8039ADC",
        ["creative SurvivalInventory over tab 6 1920"] = "8 2C65CFE2A80C8896",
        ["creative SurvivalInventory over tab 7 1920"] = "8 B0DEB74B5107014B",
        ["creative SurvivalInventory over destroy 1920"] = "8 06CFF4563975F352",
        ["over search 1920"] = "4 7E112188784E78B9",
        ["over scroll bar 1920"] = "4 5B6786EC55A19BB5",
        ["scrolled 1920"] = "7 79ADDC958ACD15E8",
        ["searched 1920"] = "5 25AA6DF9EBDABA64",
        ["searched nothing 1920"] = "5 2884A8E514562D14",
        ["carried catalogue one 1920"] = "5 290383398026585D",
        ["carried catalogue stack 1920"] = "6 06FEC81DD59A916C",
        ["carried both 1920"] = "5 290383398026585D",
    };
}
