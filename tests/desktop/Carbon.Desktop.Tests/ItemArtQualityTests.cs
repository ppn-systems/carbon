// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text.Json;
using Carbon.Desktop.Rendering.Hud.Inventory;
using Carbon.Items.Catalog;
using Carbon.Items.Definitions;
using FluentAssertions;
using Xunit;

namespace Carbon.Desktop.Tests;

/// <summary>
/// Item icon art pass (prompt #9): every icon has enough parts to read at slot size, fills its design box, and the
/// held-weapon fields stay what they were on master so swings still line up with the hand.
/// </summary>
public sealed class ItemArtQualityTests
{
    // DrawItemIcon maps the [-10..10] design box onto the slot (VectorRigRenderer.DrawItemIcon).
    private const float DesignBoxSize = 20f;

    [Fact]
    public void AllItems_WeaponsToolsArmour_HaveAtLeastSixShapes()
    {
        string[] thin =
        [
            .. LoadItemArt()
                .Where(a => a.Category is ItemCategory.Weapon or ItemCategory.Tool or ItemCategory.Armor)
                .Where(a => a.ShapeCount < 6)
                .Select(a => $"{a.Id} ({a.ShapeCount})"),
        ];

        thin.Should().BeEmpty("weapons, tools and armour need a highlight and a shadow per main part (>= 6 shapes)");
    }

    [Fact]
    public void AllItems_Materials_HaveAtLeastFourShapes()
    {
        string[] thin =
        [
            .. LoadItemArt()
                .Where(a => a.Category is not (ItemCategory.Weapon or ItemCategory.Tool or ItemCategory.Armor))
                .Where(a => a.ShapeCount < 4)
                .Select(a => $"{a.Id} ({a.ShapeCount})"),
        ];

        thin.Should().BeEmpty("materials, food and other items need a base, highlight, shadow and detail (>= 4 shapes)");
    }

    [Fact]
    public void AllItems_IconBoundingBox_FillsAtLeast65Percent()
    {
        // What the slot shows: the art's share of the design box, times the icon size the widget draws over the slot size.
        (string Slot, float IconSize, float SlotSize)[] slots =
        [
            ("hotbar", HotbarWidget.IconSize, HotbarWidget.SlotSize),
            ("backpack", InventoryModalLayout.BaseBagIconSize, InventoryModalLayout.BaseSlotSize),
            ("equipment", InventoryModalLayout.BaseEquipIconSize, InventoryModalLayout.BaseEquipSlotSize),
        ];

        string[] small =
        [
            .. LoadItemArt()
                .SelectMany(a => slots.Select(slot => (a.Id, slot.Slot,
                    Fill: MathF.Max(a.Bounds.Width, a.Bounds.Height) / DesignBoxSize * slot.IconSize / slot.SlotSize)))
                .Where(a => a.Fill < 0.65f)
                .Select(a => $"{a.Id} in {a.Slot} slot ({a.Fill:P0})"),
        ];

        small.Should().BeEmpty("the icon's longer bounding-box side must cover at least 65% of the slot edge it is drawn in");
    }

    [Fact]
    public void AllItems_GripAndScale_UnchangedFromBaseline()
    {
        string repoRoot = DesktopTestPaths.FindRepoRoot(AppContext.BaseDirectory);
        using JsonDocument baseline = JsonDocument.Parse(File.ReadAllText(
            Path.Combine(repoRoot, "tests", "desktop", "Carbon.Desktop.Tests", "TestData", "item_art_baseline.json")));
        Dictionary<string, ItemArt> current = LoadItemArt().ToDictionary(a => a.Id, StringComparer.Ordinal);

        JsonElement items = baseline.RootElement.GetProperty("items");
        items.GetArrayLength().Should().Be(current.Count, "the baseline lists every item art file");
        foreach (JsonElement expected in items.EnumerateArray())
        {
            string id = expected.GetProperty("id").GetString()!;
            current.Should().ContainKey(id);
            ItemArt art = current[id];
            art.ItemId.Should().Be(expected.GetProperty("itemId").GetUInt32(), id);
            art.GripX.Should().Be(expected.GetProperty("gripX").GetSingle(), id);
            art.GripY.Should().Be(expected.GetProperty("gripY").GetSingle(), id);
            art.RestAngleDeg.Should().Be(expected.GetProperty("restAngleDeg").GetSingle(), id);
            art.WorldScale.Should().Be(expected.GetProperty("worldScale").GetSingle(), id);
            art.HeldVisible.Should().Be(expected.GetProperty("heldVisible").GetBoolean(), id);
        }
    }

    private static List<ItemArt> LoadItemArt()
    {
        string repoRoot = DesktopTestPaths.FindRepoRoot(AppContext.BaseDirectory);
        Dictionary<string, ItemCategory> categories = ItemRules.LoadShippedDefaults().Items.All.ToArray()
            .ToDictionary(i => i.Code, i => i.Category, StringComparer.Ordinal);

        List<ItemArt> result = [];
        foreach (string file in Directory.GetFiles(Path.Combine(repoRoot, "resources", "art", "items"), "*.cvg.json"))
        {
            using JsonDocument doc = JsonDocument.Parse(File.ReadAllText(file));
            JsonElement root = doc.RootElement;
            string id = root.GetProperty("id").GetString()!;
            categories.Should().ContainKey(id, $"{Path.GetFileName(file)} must map to an items.json item");
            JsonElement shapes = root.GetProperty("shapes");
            result.Add(new ItemArt(
                id,
                root.GetProperty("itemId").GetUInt32(),
                categories[id],
                shapes.GetArrayLength(),
                ItemArtBounds.Measure(shapes),
                root.GetProperty("gripX").GetSingle(),
                root.GetProperty("gripY").GetSingle(),
                root.GetProperty("restAngleDeg").GetSingle(),
                root.GetProperty("worldScale").GetSingle(),
                root.TryGetProperty("heldVisible", out JsonElement held) && held.GetBoolean()));
        }

        result.Should().NotBeEmpty();
        return result;
    }

    private sealed record ItemArt(
        string Id,
        uint ItemId,
        ItemCategory Category,
        int ShapeCount,
        ItemArtBounds Bounds,
        float GripX,
        float GripY,
        float RestAngleDeg,
        float WorldScale,
        bool HeldVisible);
}
