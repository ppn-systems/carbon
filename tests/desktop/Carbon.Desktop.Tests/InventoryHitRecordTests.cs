// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Collections.Generic;
using System.Numerics;
using System.Text;
using Carbon.Desktop.Hud.Inventory;
using Carbon.Desktop.Hud.Inventory.Catalog;
using Carbon.Desktop.Hud.Windows.PlayerTabs;
using FluentAssertions;
using Xunit;

namespace Carbon.Desktop.Tests;

/// <summary>
/// The answer of every hit test of the inventory window over a raster of pointer positions, as before the window was split
/// into parts (prompt 268).
/// </summary>
[Collection("GameText")]
public sealed class InventoryHitRecordTests : BagRecordTestBase
{
    private const int Raster = 7;

    [Fact]
    public void TheHitTests_GiveTheRecordedAnswers()
    {
        Dictionary<string, string> actual = new(StringComparer.Ordinal);
        foreach ((int width, int height) in Views)
        {
            this.Creative(false);
            actual[$"survival {width}"] = this.Answers(width, height);
            foreach (CreativeCatalogCategory category in Enum.GetValues<CreativeCatalogCategory>())
            {
                this.Creative(true);
                this.Stage.Hud.InventoryTab.Creative.ActiveCategory = category;
                actual[$"creative {category} {width}"] = this.Answers(width, height);
            }

            this.Creative(true);
            this.Stage.Hud.InventoryTab.Creative.ActiveCategory = CreativeCatalogCategory.All;
            _ = this.Stage.Hud.InventoryTab.Creative.GetFilteredItems(this.Stage.Items.Rules.ItemCatalog);
            this.Stage.Hud.InventoryTab.Creative.ScrollRow = 3;
            actual[$"scrolled {width}"] = this.Answers(width, height);
            this.Stage.Hud.InventoryTab.Creative.SearchInput.SetText("sword");
            actual[$"searched {width}"] = this.Answers(width, height);
            this.Stage.Hud.InventoryTab.Creative.SearchInput.Clear();
        }

        this.Stage.Hud.InventoryTab.Question.OpenSplit(10, in this.Stage.World.Inventory[10]).Should().BeTrue();
        this.Creative(false);
        actual["split dialog"] = this.Answers(1280, 720);

        actual.Should().BeEquivalentTo(s_answers);
    }

    private string Answers(int width, int height)
    {
        InventoryTab tab = this.Tab;
        StringBuilder answers = new();
        for (int y = 0; y < height; y += Raster)
        {
            for (int x = 0; x < width; x += Raster)
            {
                Vector2 point = new(x, y);
                (Vector2 on, int wide, int high) = this.Stage.OnCanvas(point, width, height);
                _ = answers.Append(tab.Contains(point, width, height) ? 'W' : '-')
                    .Append(tab.HitCloseButton(point, width, height) ? 'X' : '-')
                    .Append(tab.TryHitSlot(on, wide, high, out ushort slot)
                    ? slot.ToString(System.Globalization.CultureInfo.InvariantCulture) : "-")
                    .Append(tab.Widget.TryHitTestButton(InventoryButton.Potentials, on, wide, high) ? 'P' : '-')
                    .Append(tab.Widget.TryHitTestButton(InventoryButton.Skills, on, wide, high) ? 'K' : '-')
                    .Append(tab.Widget.TryHitTestButton(InventoryButton.Sort, on, wide, high) ? 'O' : '-')
                    .Append(tab.Widget.TryHitTestButton(InventoryButton.QuickStack, on, wide, high) ? 'Q' : '-')
                    .Append((int)tab.Widget.Question.HitTest(on, wide, high))
                    .Append(tab.TryHitTestCreativeSearchBox(on, wide, high, out bool clear) ? clear ? 'C' : 'F' : '-')
                    .Append(tab.TryHitTestCreativeTrashButton(on, wide, high) ? 'D' : '-')
                    .Append(tab.TryHitTestCreativeCategoryTab(on, wide, high, out int category)
                    ? category.ToString(System.Globalization.CultureInfo.InvariantCulture) : "-")
                    .Append(tab.TryHitTestCreativeCatalogItem(this.Stage.World, on, wide, high, out ushort item, out int most)
                    ? $"{item}x{most}" : "-")
                    .Append(';');
            }
        }

        return WindowRecordStage.Digest(answers);
    }

    private static readonly Dictionary<string, string> s_answers = new(StringComparer.Ordinal)
    {
        ["survival 1280"] = "D9EF8C2CB7AB314E",
        ["creative BuildingAndStations 1280"] = "2429CBC462CA89B8",
        ["creative WeaponsAndTools 1280"] = "4E57FDB63D3212B0",
        ["creative ArmorAndAccessories 1280"] = "221F9027A29E0101",
        ["creative MaterialsAndOres 1280"] = "EB6B80F754965B64",
        ["creative FoodAndAlchemy 1280"] = "C03F02883817F072",
        ["creative TomesAndSpecial 1280"] = "BE23DE62BCED9620",
        ["creative All 1280"] = "252E16B0F465BED5",
        ["creative SurvivalInventory 1280"] = "5716873C1CEBB91A",
        ["scrolled 1280"] = "0F3E6AED899FA292",
        ["searched 1280"] = "BAB0F56E940942F5",
        ["survival 1920"] = "8E8500ACD044DCAF",
        ["creative BuildingAndStations 1920"] = "98011F8A5B22CDCD",
        ["creative WeaponsAndTools 1920"] = "63C81F4A6A76CB9D",
        ["creative ArmorAndAccessories 1920"] = "2703B4A9AC4B3296",
        ["creative MaterialsAndOres 1920"] = "1C33FDD803C88B57",
        ["creative FoodAndAlchemy 1920"] = "383353DC5D188ABB",
        ["creative TomesAndSpecial 1920"] = "53855BEB116FE2EB",
        ["creative All 1920"] = "D58E62F717CB88D8",
        ["creative SurvivalInventory 1920"] = "74F0501E3831D547",
        ["scrolled 1920"] = "1B6974AC600956E8",
        ["searched 1920"] = "0DEF18EB7D2988C4",
        ["split dialog"] = "623321802377C8ED",
    };
}
