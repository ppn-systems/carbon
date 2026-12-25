// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Collections.Generic;
using System.Numerics;
using System.Text;
using Carbon.Desktop.Hud.Character;
using Carbon.Desktop.Hud.Inventory;
using Carbon.Desktop.Hud.Windows;
using Carbon.Items.Catalog;
using Carbon.Graphics.Batching.Common;
using Carbon.Items.Containers;
using FluentAssertions;
using NSubstitute;
using Xunit;
using Carbon.Desktop.Abstractions.Localization;
using Carbon.Desktop.Tests.Fakes;

namespace Carbon.Desktop.Tests;

/// <summary>
/// The inventory window as it was before it was split into parts (prompt 268): every frame it draws, over the figure, the
/// cells, the buttons, the creative catalogue, a carried stack, the cards and the dialog, and the answer of every hit test
/// over a raster of pointer positions. Keyboard focus is not recorded.
/// </summary>
[Collection("GameText")]
public sealed class BagWindowRecordTests : IDisposable
{
    private const int Raster = 7;

    private static readonly (int Width, int Height)[] s_views = [(1280, 720), (1920, 1080)];

    private readonly ILocalizer _previous = GameText.Current;
    private readonly WindowRecordStage _stage = new();

    public BagWindowRecordTests()
    {
        GameText.Current = new KeyLocalizer();
        ItemSlot[] bag = _stage.World.Inventory;
        bag[0] = new ItemSlot(StarterGameCatalog.IronSword, 1, Durability: 60f, Enchantments: default);
        bag[9] = new ItemSlot(StarterGameCatalog.IronSword, 1, Durability: 12f);
        bag[10] = new ItemSlot(1, 57);
        bag[14] = new ItemSlot(2, 9);
        bag[PlayerInventoryLayout.ChestSlot] = new ItemSlot(StarterGameCatalog.IronSword, 1, Durability: 30f);
        _stage.World.Inner.ActiveCharacterName.Returns("Lan");
        _stage.World.Inner.LocalPlayerPotential.Returns(250UL);
        _stage.World.Inner.LocalPlayerGold.Returns(1234L);
        _ = _stage.State.Marks.ToggleFavorite(1);
        _stage.State.ActivePlayerTab = PlayerModalTab.Inventory;
    }

    public void Dispose()
    {
        GameText.Current = _previous;
        _stage.Dispose();
    }

    [Fact]
    public void TheWindow_DrawsTheRecordedFrames()
    {
        Dictionary<string, string> actual = new(StringComparer.Ordinal);
        foreach ((int width, int height) in s_views)
        {
            this.RecordSurvival(actual, width, height);
            this.RecordCreative(actual, width, height);
        }

        this.RecordDialogs(actual);

        actual.Should().BeEquivalentTo(s_frames);
    }

    [Fact]
    public void TheWindow_DrawsTheCarriedSlotTheStateHolds()
    {
        string atRest = _stage.Picture(this.Tab, 1280, 720, mouse: null);

        _stage.State.CarriedInventorySlot = 9;

        _stage.Picture(this.Tab, 1280, 720, mouse: null).Should().NotBe(
            atRest, "the bag highlights the slot the scene's state carries, not a copy of its own");
    }

    [Fact]
    public void TheHitTests_GiveTheRecordedAnswers()
    {
        Dictionary<string, string> actual = new(StringComparer.Ordinal);
        foreach ((int width, int height) in s_views)
        {
            this.Creative(false);
            actual[$"survival {width}"] = this.Answers(width, height);
            foreach (CreativeCatalogCategory category in Enum.GetValues<CreativeCatalogCategory>())
            {
                this.Creative(true);
                _stage.State.CreativeCatalog.ActiveCategory = category;
                actual[$"creative {category} {width}"] = this.Answers(width, height);
            }

            this.Creative(true);
            _stage.State.CreativeCatalog.ActiveCategory = CreativeCatalogCategory.All;
            _ = _stage.State.CreativeCatalog.GetFilteredItems(_stage.Items.Rules.ItemCatalog);
            _stage.State.CreativeCatalog.ScrollRow = 3;
            actual[$"scrolled {width}"] = this.Answers(width, height);
            _stage.State.CreativeCatalog.SearchInput.SetText("sword");
            actual[$"searched {width}"] = this.Answers(width, height);
            _stage.State.CreativeCatalog.SearchInput.Clear();
        }

        _stage.Hud.InventoryDialog.OpenSplit(10, in _stage.World.Inventory[10]).Should().BeTrue();
        this.Creative(false);
        actual["split dialog"] = this.Answers(1280, 720);

        actual.Should().BeEquivalentTo(s_answers);
    }

    private void Creative(bool creative)
    {
        _stage.State.IsCreativeMode = creative;
        _stage.World.Inner.IsLocalPlayerCreative.Returns(creative);
    }

    private InventoryTab Tab => _stage.Hud.InventoryTab;

    private void RecordSurvival(Dictionary<string, string> record, int width, int height)
    {
        this.Creative(false);
        PlayerModalLayout layout = InventoryModalLayout.Compute(width, height, showCreativeCatalog: false);
        record[$"survival {width}"] = _stage.Picture(this.Tab, width, height, null);
        foreach ((string name, Vector2 point) in Points(in layout))
        {
            record[$"survival over {name} {width}"] = _stage.Picture(this.Tab, width, height, point);
        }

        foreach (int slot in (int[])[9, PlayerInventoryLayout.ChestSlot])
        {
            _stage.State.CarriedInventorySlot = slot;
            _stage.State.PointerDown = true;
            Vector2 over = WindowRecordStage.Middle(InventoryModalLayout.GetSlotRect(in layout, 11));
            record[$"carried {slot} {width}"] = _stage.Picture(this.Tab, width, height, over);
            _stage.State.CarriedInventorySlot = -1;
            _stage.State.PointerDown = false;
        }

        // A button held down.
        _stage.State.PointerDown = true;
        record[$"survival held sort {width}"] = _stage.Picture(this.Tab, width, height, WindowRecordStage.Middle(InventoryModalLayout.GetSortButtonRect(in layout)));
        _stage.State.PointerDown = false;
    }

    private void RecordCreative(Dictionary<string, string> record, int width, int height)
    {
        this.Creative(true);
        CreativeCatalogState catalog = _stage.State.CreativeCatalog;
        PlayerModalLayout layout = InventoryModalLayout.Compute(width, height, showCreativeCatalog: true);
        foreach (CreativeCatalogCategory category in Enum.GetValues<CreativeCatalogCategory>())
        {
            catalog.ActiveCategory = category;
            record[$"creative {category} {width}"] = _stage.Picture(this.Tab, width, height, null);
            Vector2 item = WindowRecordStage.Middle(CreativeCatalogLayout.GetGridSlotRect(in layout, 2));
            record[$"creative {category} over item {width}"] = _stage.Picture(this.Tab, width, height, item);
        }

        foreach (CreativeCatalogCategory category in (CreativeCatalogCategory[])[CreativeCatalogCategory.All, CreativeCatalogCategory.SurvivalInventory])
        {
            catalog.ActiveCategory = category;
            foreach ((string name, Vector2 point) in Points(in layout))
            {
                record[$"creative {category} over {name} {width}"] = _stage.Picture(this.Tab, width, height, point);
            }

            for (int tab = 0; tab < CreativeCatalogLayout.TabCount; tab++)
            {
                RectangleF rect = CreativeCatalogLayout.GetTabRect(in layout, tab, (int)category == tab);
                record[$"creative {category} over tab {tab} {width}"] = _stage.Picture(this.Tab, width, height, WindowRecordStage.Middle(in rect));
            }

            record[$"creative {category} over destroy {width}"] =
                _stage.Picture(this.Tab, width, height, WindowRecordStage.Middle(CreativeCatalogLayout.GetDestroySlotRect(in layout)));
        }

        catalog.ActiveCategory = CreativeCatalogCategory.All;
        record[$"over search {width}"] = _stage.Picture(this.Tab, width, height, WindowRecordStage.Middle(CreativeCatalogLayout.GetSearchBoxRect(in layout)));
        record[$"over scroll bar {width}"] = _stage.Picture(this.Tab, width, height, WindowRecordStage.Middle(CreativeCatalogLayout.GetScrollbarTrackRect(in layout)));
        _ = catalog.GetFilteredItems(_stage.Items.Rules.ItemCatalog);
        catalog.ScrollRow = 3;
        record[$"scrolled {width}"] = _stage.Picture(this.Tab, width, height, WindowRecordStage.Middle(CreativeCatalogLayout.GetGridSlotRect(in layout, 12)));
        catalog.SearchInput.IsFocused = true;
        catalog.SearchInput.SetText("sword");
        record[$"searched {width}"] = _stage.Picture(this.Tab, width, height, WindowRecordStage.Middle(CreativeCatalogLayout.GetClearSearchRect(in layout)));
        catalog.SearchInput.SetText("nothing is called this");
        record[$"searched nothing {width}"] = _stage.Picture(this.Tab, width, height, WindowRecordStage.Middle(CreativeCatalogLayout.GetGridSlotRect(in layout, 0)));
        catalog.SearchInput.Clear();
        catalog.SearchInput.IsFocused = false;

        Vector2 over = WindowRecordStage.Middle(CreativeCatalogLayout.GetGridSlotRect(in layout, 20));
        catalog.CarriedItemId = (ushort)StarterGameCatalog.IronSword;
        catalog.CarriedQuantity = 1;
        record[$"carried catalogue one {width}"] = _stage.Picture(this.Tab, width, height, over);
        catalog.CarriedItemId = 1;
        catalog.CarriedQuantity = 64;
        record[$"carried catalogue stack {width}"] = _stage.Picture(this.Tab, width, height, over);
        _stage.State.CarriedInventorySlot = 9;
        record[$"carried both {width}"] = _stage.Picture(this.Tab, width, height, over);
        _stage.State.CarriedInventorySlot = -1;
        catalog.ClearCarried();
    }

    private void RecordDialogs(Dictionary<string, string> record)
    {
        this.Creative(false);
        InventoryDialogState dialog = _stage.Hud.InventoryDialog;
        ItemSlot stack = _stage.World.Inventory[10];
        _ = dialog.OpenSplit(10, in stack);
        record["split dialog"] = _stage.Picture(this.Tab, 1280, 720, new Vector2(5f, 5f));
        dialog.OpenConfirmDrop(10, in stack, 0);
        record["drop dialog"] = _stage.Picture(this.Tab, 1280, 720, null);
        dialog.OpenConfirmDestroy(10, in stack);
        record["destroy dialog"] = _stage.Picture(this.Tab, 1280, 720, null);
        dialog.OpenConfirmClearBag(10, in stack);
        record["clear bag dialog"] = _stage.Picture(this.Tab, 1280, 720, null);
    }

    private static IEnumerable<(string Name, Vector2 Point)> Points(in PlayerModalLayout layout) =>
    [
        ("bag item", WindowRecordStage.Middle(InventoryModalLayout.GetSlotRect(in layout, 9))),
        ("favourite", WindowRecordStage.Middle(InventoryModalLayout.GetSlotRect(in layout, 10))),
        ("hotbar item", WindowRecordStage.Middle(InventoryModalLayout.GetSlotRect(in layout, 0))),
        ("empty cell", WindowRecordStage.Middle(InventoryModalLayout.GetSlotRect(in layout, 20))),
        ("worn item", WindowRecordStage.Middle(InventoryModalLayout.GetSlotRect(in layout, PlayerInventoryLayout.ChestSlot))),
        ("empty helmet", WindowRecordStage.Middle(InventoryModalLayout.GetSlotRect(in layout, PlayerInventoryLayout.HeadSlot))),
        ("potentials", WindowRecordStage.Middle(InventoryModalLayout.GetCharacterDetailsButtonRect(in layout))),
        ("skills", WindowRecordStage.Middle(InventoryModalLayout.GetSkillsButtonRect(in layout))),
        ("sort", WindowRecordStage.Middle(InventoryModalLayout.GetSortButtonRect(in layout))),
        ("quick stack", WindowRecordStage.Middle(InventoryModalLayout.GetQuickStackButtonRect(in layout))),
        ("figure", WindowRecordStage.Middle(InventoryModalLayout.GetPaperDollRect(in layout))),
        ("summary", WindowRecordStage.Middle(InventoryModalLayout.GetSummaryCardRect(in layout))),
        ("close", new Vector2(layout.Ox + layout.PanelW - 16f, layout.Oy + 16f)),
    ];

    private string Answers(int width, int height)
    {
        InventoryTab tab = this.Tab;
        StringBuilder answers = new();
        for (int y = 0; y < height; y += Raster)
        {
            for (int x = 0; x < width; x += Raster)
            {
                Vector2 point = new(x, y);
                _ = answers.Append(tab.Contains(point, width, height) ? 'W' : '-')
                    .Append(tab.HitCloseButton(point, width, height) ? 'X' : '-')
                    .Append(tab.TryHitTestInventorySlot(point, width, height, out ushort slot) ? slot.ToString(System.Globalization.CultureInfo.InvariantCulture) : "-")
                    .Append(tab.TryHitTestInventoryCharacterDetailsButton(point, width, height) ? 'P' : '-')
                    .Append(tab.TryHitTestInventorySkillsButton(point, width, height) ? 'K' : '-')
                    .Append(tab.TryHitTestInventorySortButton(point, width, height) ? 'O' : '-')
                    .Append(tab.TryHitTestInventoryQuickStackButton(point, width, height) ? 'Q' : '-')
                    .Append((int)tab.HitTestInventoryDialog(point, width, height))
                    .Append(tab.TryHitTestCreativeSearchBox(point, width, height, out bool clear) ? clear ? 'C' : 'F' : '-')
                    .Append(tab.TryHitTestCreativeTrashButton(point, width, height) ? 'D' : '-')
                    .Append(tab.TryHitTestCreativeCategoryTab(point, width, height, out int category) ? category.ToString(System.Globalization.CultureInfo.InvariantCulture) : "-")
                    .Append(tab.TryHitTestCreativeCatalogItem(_stage.World, point, width, height, out ushort item, out int most) ? $"{item}x{most}" : "-")
                    .Append(';');
            }
        }

        return WindowRecordStage.Digest(answers);
    }

    private static readonly Dictionary<string, string> s_frames = new(StringComparer.Ordinal)
    {
        ["survival 1280"] = "6 26E794B1349A5009",
        ["survival over bag item 1280"] = "10 9F5BD3690B477DB3",
        ["survival over favourite 1280"] = "10 53A2B58CD9A539E0",
        ["survival over hotbar item 1280"] = "10 B003BF8EC9682E1B",
        ["survival over empty cell 1280"] = "6 5FB7062DA95F8DFE",
        ["survival over worn item 1280"] = "10 7F92AB1E45335735",
        ["survival over empty helmet 1280"] = "6 34785666AC7C9D0E",
        ["survival over potentials 1280"] = "6 0871312930AD3960",
        ["survival over skills 1280"] = "6 307435AF17383DC8",
        ["survival over sort 1280"] = "6 D3D605638113CD10",
        ["survival over quick stack 1280"] = "6 3C0911578D91C41E",
        ["survival over figure 1280"] = "6 26E794B1349A5009",
        ["survival over summary 1280"] = "6 26E794B1349A5009",
        ["survival over close 1280"] = "6 E56C2AEDA4A3946A",
        ["carried 9 1280"] = "7 2EF14AB92CF101F3",
        ["carried 37 1280"] = "7 FF3A482B46A4A2FA",
        ["survival held sort 1280"] = "6 9D3C0B29632C2267",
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
        ["creative SurvivalInventory over bag item 1280"] = "10 F73039FDA2B8480F",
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
        ["survival 1920"] = "6 A1C6E218A9302F9F",
        ["survival over bag item 1920"] = "10 FFA6B71E4B1F5615",
        ["survival over favourite 1920"] = "10 997EBB3798C6FFAF",
        ["survival over hotbar item 1920"] = "10 8A8200BC08D148D7",
        ["survival over empty cell 1920"] = "6 C912B95B499B6BAF",
        ["survival over worn item 1920"] = "10 C6C5ECDB9233529E",
        ["survival over empty helmet 1920"] = "6 D19932BEAB75F621",
        ["survival over potentials 1920"] = "6 96A7354C94D6D265",
        ["survival over skills 1920"] = "6 A18AB72C7ED74011",
        ["survival over sort 1920"] = "6 D7AA2EAFD7B9B6F1",
        ["survival over quick stack 1920"] = "6 9C1CABCEF2597E86",
        ["survival over figure 1920"] = "6 A1C6E218A9302F9F",
        ["survival over summary 1920"] = "6 A1C6E218A9302F9F",
        ["survival over close 1920"] = "6 F2F5107ECFAEA220",
        ["carried 9 1920"] = "7 3FCF6E8705706E52",
        ["carried 37 1920"] = "7 6E3D0E7EADAF9B85",
        ["survival held sort 1920"] = "6 D9B04386D4346447",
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
        ["creative SurvivalInventory over bag item 1920"] = "10 23881950C4731C67",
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
        ["split dialog"] = "11 5659B60004C21951",
        ["drop dialog"] = "10 AA89BD95F4F3B2CB",
        ["destroy dialog"] = "10 669CC41CD9404586",
        ["clear bag dialog"] = "10 78CC69924E4D69E7",
    };

    private static readonly Dictionary<string, string> s_answers = new(StringComparer.Ordinal)
    {
        ["survival 1280"] = "0327693B2B6B7113",
        ["creative BuildingAndStations 1280"] = "2429CBC462CA89B8",
        ["creative WeaponsAndTools 1280"] = "4A8D5E3D5B4AC15D",
        ["creative ArmorAndAccessories 1280"] = "221F9027A29E0101",
        ["creative MaterialsAndOres 1280"] = "EB6B80F754965B64",
        ["creative FoodAndAlchemy 1280"] = "C03F02883817F072",
        ["creative TomesAndSpecial 1280"] = "BE23DE62BCED9620",
        ["creative All 1280"] = "252E16B0F465BED5",
        ["creative SurvivalInventory 1280"] = "B795CC7E77010BA4",
        ["scrolled 1280"] = "0F3E6AED899FA292",
        ["searched 1280"] = "BAB0F56E940942F5",
        ["survival 1920"] = "4AAE38D9D3516C7B",
        ["creative BuildingAndStations 1920"] = "98011F8A5B22CDCD",
        ["creative WeaponsAndTools 1920"] = "EF902DFD2D0DBC6A",
        ["creative ArmorAndAccessories 1920"] = "2703B4A9AC4B3296",
        ["creative MaterialsAndOres 1920"] = "1C33FDD803C88B57",
        ["creative FoodAndAlchemy 1920"] = "383353DC5D188ABB",
        ["creative TomesAndSpecial 1920"] = "53855BEB116FE2EB",
        ["creative All 1920"] = "D58E62F717CB88D8",
        ["creative SurvivalInventory 1920"] = "B7D3D86802290C4A",
        ["scrolled 1920"] = "1B6974AC600956E8",
        ["searched 1920"] = "0DEF18EB7D2988C4",
        ["split dialog"] = "0D2F63D21F0D1399",
    };
}
