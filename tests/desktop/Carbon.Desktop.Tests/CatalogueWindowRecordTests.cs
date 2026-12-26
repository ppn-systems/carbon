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
        ["creative WeaponsAndTools 1280"] = "4 484F4EF0D21618BD",
        ["creative WeaponsAndTools over item 1280"] = "8 F35A515066287698",
        ["creative ArmorAndAccessories 1280"] = "4 FFD8207DC6979801",
        ["creative ArmorAndAccessories over item 1280"] = "8 5E15B7DAE9F36C90",
        ["creative MaterialsAndOres 1280"] = "4 323AD5935F9BA9AD",
        ["creative MaterialsAndOres over item 1280"] = "7 47CD4C5C5965C412",
        ["creative FoodAndAlchemy 1280"] = "4 85E82DF6D5D0A4C5",
        ["creative FoodAndAlchemy over item 1280"] = "8 CAA4E4F94CCB3497",
        ["creative TomesAndSpecial 1280"] = "4 AAA6642DCD134CB4",
        ["creative TomesAndSpecial over item 1280"] = "8 20FDFEA63FB1ED60",
        ["creative All 1280"] = "4 67EC1BC9E659144E",
        ["creative All over item 1280"] = "8 4AFC6144EDDAF8B8",
        ["creative SurvivalInventory 1280"] = "6 6D47CC429A34AE51",
        ["creative SurvivalInventory over item 1280"] = "6 6D47CC429A34AE51",
        ["creative All over bag item 1280"] = "8 704C60A45BAE68DA",
        ["creative All over favourite 1280"] = "7 4BD8BB5AEA587B41",
        ["creative All over hotbar item 1280"] = "8 ECDFD08C8E15AEA1",
        ["creative All over empty cell 1280"] = "7 9054086A2A83F220",
        ["creative All over worn item 1280"] = "8 9D6F535100837447",
        ["creative All over empty helmet 1280"] = "8 D808D5B064FBBF64",
        ["creative All over potentials 1280"] = "4 6B901D5641103684",
        ["creative All over skills 1280"] = "4 6B901D5641103684",
        ["creative All over sort 1280"] = "4 6B901D5641103684",
        ["creative All over quick stack 1280"] = "4 6B901D5641103684",
        ["creative All over figure 1280"] = "4 67EC1BC9E659144E",
        ["creative All over summary 1280"] = "8 A11DE8E63994FEDF",
        ["creative All over close 1280"] = "4 D2D156CA659D3E58",
        ["creative All over tab 0 1280"] = "6 DA53C8697E0FF9E7",
        ["creative All over tab 1 1280"] = "6 E68EEFA2250A499D",
        ["creative All over tab 2 1280"] = "6 0FC2B7E4F726A7EC",
        ["creative All over tab 3 1280"] = "6 D951570801849F9F",
        ["creative All over tab 4 1280"] = "6 9B671094F5FC22F4",
        ["creative All over tab 5 1280"] = "6 A018DF515215B2C7",
        ["creative All over tab 6 1280"] = "6 C8CCBFF4CCA8A3C3",
        ["creative All over tab 7 1280"] = "6 52FFF27E7E6BF9EA",
        ["creative All over destroy 1280"] = "6 DF737AA0B5D78FD6",
        ["creative SurvivalInventory over bag item 1280"] = "10 1EE493C46D521E49",
        ["creative SurvivalInventory over favourite 1280"] = "10 19438767A1B86EE9",
        ["creative SurvivalInventory over hotbar item 1280"] = "10 39E268E1806DF4B2",
        ["creative SurvivalInventory over empty cell 1280"] = "6 00C762A8DD54329E",
        ["creative SurvivalInventory over worn item 1280"] = "10 BAC3B9B56CAE5078",
        ["creative SurvivalInventory over empty helmet 1280"] = "6 697D40E3FA3F4ECC",
        ["creative SurvivalInventory over potentials 1280"] = "8 E9610E8A925BE432",
        ["creative SurvivalInventory over skills 1280"] = "8 8D6967D0A7AF33EF",
        ["creative SurvivalInventory over sort 1280"] = "8 62CACDD8E5DFF4DB",
        ["creative SurvivalInventory over quick stack 1280"] = "8 F99D197D402914F6",
        ["creative SurvivalInventory over figure 1280"] = "6 6D47CC429A34AE51",
        ["creative SurvivalInventory over summary 1280"] = "6 6D47CC429A34AE51",
        ["creative SurvivalInventory over close 1280"] = "6 9EF0E326FABA37D7",
        ["creative SurvivalInventory over tab 0 1280"] = "8 A8EB5F8AB00877A4",
        ["creative SurvivalInventory over tab 1 1280"] = "8 6C5D27E5A0B53E38",
        ["creative SurvivalInventory over tab 2 1280"] = "8 4CDBF3163565C6F5",
        ["creative SurvivalInventory over tab 3 1280"] = "8 5C1EF1625390DCA5",
        ["creative SurvivalInventory over tab 4 1280"] = "8 66C821957F590703",
        ["creative SurvivalInventory over tab 5 1280"] = "8 332D2737879ED6A5",
        ["creative SurvivalInventory over tab 6 1280"] = "8 8C4AC61B066C6240",
        ["creative SurvivalInventory over tab 7 1280"] = "8 ED70A44FD9FEC1C3",
        ["creative SurvivalInventory over destroy 1280"] = "8 69D4471CA0003A3A",
        ["over search 1280"] = "4 6B901D5641103684",
        ["over scroll bar 1280"] = "4 8D8D93448CF99A6F",
        ["scrolled 1280"] = "7 6039B20FD23E2527",
        ["searched 1280"] = "5 B139388F5E950CD8",
        ["searched nothing 1280"] = "5 D9343A941F2139E4",
        ["carried catalogue one 1280"] = "5 7E68D73F7CB89CE8",
        ["carried catalogue stack 1280"] = "6 AED27EC85EAB7F41",
        ["carried both 1280"] = "5 7E68D73F7CB89CE8",
        ["creative BuildingAndStations 1920"] = "4 4E6B1040E9A91B02",
        ["creative BuildingAndStations over item 1920"] = "7 DFCFA4895261ACF2",
        ["creative WeaponsAndTools 1920"] = "4 756487BFEC43BE69",
        ["creative WeaponsAndTools over item 1920"] = "8 BE0E6D296DBBC1B6",
        ["creative ArmorAndAccessories 1920"] = "4 AD97D5A095B00AB3",
        ["creative ArmorAndAccessories over item 1920"] = "8 DC0691CF09C6239C",
        ["creative MaterialsAndOres 1920"] = "4 78CD7BE82E0B06A3",
        ["creative MaterialsAndOres over item 1920"] = "7 637280B3595DED6A",
        ["creative FoodAndAlchemy 1920"] = "4 413E29F208EE1F27",
        ["creative FoodAndAlchemy over item 1920"] = "8 9F355887C0EEC451",
        ["creative TomesAndSpecial 1920"] = "4 4CA7AB7E3B4962A4",
        ["creative TomesAndSpecial over item 1920"] = "8 1865954301E92EA5",
        ["creative All 1920"] = "4 0220709DD4B56F5A",
        ["creative All over item 1920"] = "8 02B7DFE020FAC943",
        ["creative SurvivalInventory 1920"] = "6 EB9F50CF402A6FCA",
        ["creative SurvivalInventory over item 1920"] = "6 EB9F50CF402A6FCA",
        ["creative All over bag item 1920"] = "8 985654B8F3869C85",
        ["creative All over favourite 1920"] = "7 366C2BBDE07754FF",
        ["creative All over hotbar item 1920"] = "8 D77BD8608C6B662A",
        ["creative All over empty cell 1920"] = "7 40154A58EA8A46C2",
        ["creative All over worn item 1920"] = "8 0F40232FCE371094",
        ["creative All over empty helmet 1920"] = "8 E5E4DD4124E570E4",
        ["creative All over potentials 1920"] = "4 12602BB54A9A9546",
        ["creative All over skills 1920"] = "4 12602BB54A9A9546",
        ["creative All over sort 1920"] = "4 12602BB54A9A9546",
        ["creative All over quick stack 1920"] = "4 12602BB54A9A9546",
        ["creative All over figure 1920"] = "4 0220709DD4B56F5A",
        ["creative All over summary 1920"] = "8 41050A7ECA14857F",
        ["creative All over close 1920"] = "4 AE8AB320F8555D41",
        ["creative All over tab 0 1920"] = "6 CECB05F6AF275650",
        ["creative All over tab 1 1920"] = "6 B61E2AB76B284AB4",
        ["creative All over tab 2 1920"] = "6 356F6CF9271CE9EF",
        ["creative All over tab 3 1920"] = "6 EE2B9C17EEF5832D",
        ["creative All over tab 4 1920"] = "6 A663D84266A4F9B1",
        ["creative All over tab 5 1920"] = "6 722F810DAB4C3370",
        ["creative All over tab 6 1920"] = "6 8664CC6925BE4B00",
        ["creative All over tab 7 1920"] = "6 52DDE03DCBC29865",
        ["creative All over destroy 1920"] = "6 EFDD26A1A6ED9F7B",
        ["creative SurvivalInventory over bag item 1920"] = "10 1328C9014E93C197",
        ["creative SurvivalInventory over favourite 1920"] = "10 640D3CEA9DD847F4",
        ["creative SurvivalInventory over hotbar item 1920"] = "10 0064ACEE3CD3FCD8",
        ["creative SurvivalInventory over empty cell 1920"] = "6 74F9E67D8BB7B70C",
        ["creative SurvivalInventory over worn item 1920"] = "10 F879120BD1A0DD82",
        ["creative SurvivalInventory over empty helmet 1920"] = "6 CD9D44F9F0DFB6B5",
        ["creative SurvivalInventory over potentials 1920"] = "8 8335D9CE5492E094",
        ["creative SurvivalInventory over skills 1920"] = "8 2FB5C1DBB183E1BE",
        ["creative SurvivalInventory over sort 1920"] = "8 AA92D9BB251F2E01",
        ["creative SurvivalInventory over quick stack 1920"] = "8 22125A01B8B3E652",
        ["creative SurvivalInventory over figure 1920"] = "6 EB9F50CF402A6FCA",
        ["creative SurvivalInventory over summary 1920"] = "6 EB9F50CF402A6FCA",
        ["creative SurvivalInventory over close 1920"] = "6 77F97F3523990C33",
        ["creative SurvivalInventory over tab 0 1920"] = "8 A80E37767F810BD6",
        ["creative SurvivalInventory over tab 1 1920"] = "8 9A2F42B1B6E8FB75",
        ["creative SurvivalInventory over tab 2 1920"] = "8 8A93163CA7470801",
        ["creative SurvivalInventory over tab 3 1920"] = "8 B6BCE0A1773D1487",
        ["creative SurvivalInventory over tab 4 1920"] = "8 6C34A71D1B42EA75",
        ["creative SurvivalInventory over tab 5 1920"] = "8 DFF95852279CB429",
        ["creative SurvivalInventory over tab 6 1920"] = "8 9B78694B00E0E541",
        ["creative SurvivalInventory over tab 7 1920"] = "8 6C4B4F841146626C",
        ["creative SurvivalInventory over destroy 1920"] = "8 EA123B5AC60EF522",
        ["over search 1920"] = "4 12602BB54A9A9546",
        ["over scroll bar 1920"] = "4 218BAC196A9EB434",
        ["scrolled 1920"] = "7 2FB5D2BE4670C324",
        ["searched 1920"] = "5 D4C2DB9EDC8131AB",
        ["searched nothing 1920"] = "5 0D6717A6D68DA615",
        ["carried catalogue one 1920"] = "5 0A0CF23AC9383ED7",
        ["carried catalogue stack 1920"] = "6 D6E201F74400D713",
        ["carried both 1920"] = "5 0A0CF23AC9383ED7",
    };
}
