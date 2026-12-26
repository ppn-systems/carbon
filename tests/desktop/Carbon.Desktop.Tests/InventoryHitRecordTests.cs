// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Collections.Generic;
using System.Numerics;
using System.Text;
using Carbon.Desktop.Hud.Inventory;
using Carbon.Desktop.Hud.Windows;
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

        this.Stage.Hud.InventoryDialog.OpenSplit(10, in this.Stage.World.Inventory[10]).Should().BeTrue();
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
                    .Append(tab.TryHitTestInventorySlot(point, width, height, out ushort slot)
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
