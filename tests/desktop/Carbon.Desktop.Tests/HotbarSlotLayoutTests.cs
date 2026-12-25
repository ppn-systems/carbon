// Copyright (c) 2026 PPN Systems. All rights reserved.

using Carbon.Desktop.Hud.ItemCells;
using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text.Json;
using Carbon.Desktop.Hud.Inventory;
using Carbon.Graphics.Batching.Common;
using Carbon.Items.Catalog;
using FluentAssertions;
using Xunit;

namespace Carbon.Desktop.Tests;

/// <summary>
/// Hotbar slot layout: the durability bar runs along the slot's bottom edge and never covers any part of the icon of an
/// item that has durability.
/// </summary>
public sealed class HotbarSlotLayoutTests
{
    // Design units per icon edge (GearIcon scales the art by size / 20 around its origin).
    private const float DesignBoxSize = 20f;

    // ItemArtBounds measures fills only; drawn outlines add up to this much per side.
    private const float OutlineMargin = 0.7f;

    [Fact]
    public void Hotbar_DurabilityBar_DoesNotOverlapIcon()
    {
        RectangleF bar = ItemCell.WearRect(new RectangleF(0f, 0f, HotbarWidget.SlotSize, HotbarWidget.SlotSize));
        float iconCenterY = HotbarWidget.SlotSize * HotbarWidget.IconCenterShare;
        float pxPerUnit = HotbarWidget.IconSize / DesignBoxSize;
        HashSet<string> durable = new(
            ItemRules.LoadShippedDefaults().Items.All.ToArray().Where(a => a.MaxDurability > 0f).Select(a => a.Code),
            StringComparer.Ordinal);

        string repoRoot = DesktopTestPaths.FindRepoRoot(AppContext.BaseDirectory);
        List<string> overlapping = [];
        int checkedIcons = 0;
        foreach (string file in Directory.GetFiles(Path.Combine(repoRoot, "resources", "art", "items"), "*.cvg.json"))
        {
            using JsonDocument doc = JsonDocument.Parse(File.ReadAllText(file));
            string id = doc.RootElement.GetProperty("id").GetString()!;
            if (!durable.Contains(id))
            {
                continue;
            }

            checkedIcons++;
            ItemArtBounds bounds = ItemArtBounds.Measure(doc.RootElement.GetProperty("shapes"));
            float iconBottom = iconCenterY + ((bounds.MaxY + OutlineMargin) * pxPerUnit);
            if (iconBottom >= bar.Y)
            {
                overlapping.Add($"{id} (icon bottom {iconBottom:0.0}px, bar top {bar.Y:0.0}px)");
            }
        }

        checkedIcons.Should().BeGreaterThan(0);
        overlapping.Should().BeEmpty("the durability bar sits below every durable item's icon");
        (bar.Y + bar.Height).Should().BeLessThanOrEqualTo(HotbarWidget.SlotSize - 1f, "the bar stays inside the slot");
        bar.Height.Should().Be(ItemCell.WearHeight);
    }
}
