// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Collections.Generic;
using System.Numerics;
using Carbon.Desktop.Abstractions.Localization;
using Carbon.Desktop.Abstractions.World;
using Carbon.Desktop.Hud.Inventory;
using Carbon.Desktop.Hud.Tooltips;
using Carbon.Desktop.Ui.Fonts;
using Carbon.Desktop.Ui.Skin;
using Carbon.Graphics.Batching;
using Carbon.Graphics.Batching.Common;
using Carbon.Graphics.Batching.Geometry;
using Carbon.Graphics.Batching.Sprites;
using Carbon.Items.Catalog;
using Carbon.Items.Containers;
using Carbon.Items.Definitions;

namespace Carbon.Desktop.Hud.Trade;

/// <summary>
/// The full item card of the slot under the cursor in the trader, chest and vault windows. One per window: the lines are
/// rebuilt only when the hovered item changes.
/// </summary>
/// <param name="showValue">
/// <see langword="false"/> beside a trader's prices, where the catalog value would read as a second price.
/// </param>
internal sealed class ItemHoverCard(bool showValue = true)
{
    private readonly ItemTooltipBuilder _tooltip = new();
    private readonly List<ItemTooltipLine> _lines = new(16);

    /// <summary>Gets the lines shown for <paramref name="item"/>.</summary>
    public IReadOnlyList<ItemTooltipLine> Lines(IWorldReadModel world, in ItemSlot item)
    {
        ArgumentNullException.ThrowIfNull(world);
        Span<ItemSlot> bag = stackalloc ItemSlot[PlayerInventoryLayout.TotalCapacity];
        world.CopyInventorySlots(bag);

        // Slot index 0: a chest or stock slot is never "equipped".
        if (!_tooltip.Update(world.Items, 0, in item, ushort.MaxValue, world.Foods, bag))
        {
            return _lines;
        }

        _lines.Clear();
        string? value = showValue ? null : ValueLine(world, in item);
        for (int i = 0; i < _tooltip.Lines.Count; i++)
        {
            if (value is null || !string.Equals(_tooltip.Lines[i].Text, value, StringComparison.Ordinal))
            {
                _lines.Add(_tooltip.Lines[i]);
            }
        }

        return _lines;
    }

    /// <summary>Draws the card of <paramref name="item"/> beside <paramref name="anchor"/>.</summary>
    public void Render(
        SpriteBatch spriteBatch,
        GeometryBatch geometryBatch,
        GameFontSet fonts,
        Matrix4x4 screenProj,
        IWorldReadModel world,
        in ItemSlot item,
        in RectangleF anchor,
        in RectangleF window,
        int viewportWidth,
        int viewportHeight)
    {
        IReadOnlyList<ItemTooltipLine> lines = this.Lines(world, in item);
        if (lines.Count == 0)
        {
            return;
        }

        RectangleF tip = TooltipRenderer.Place(lines, fonts, in anchor, in window, viewportWidth, viewportHeight);
        ItemRarity rarity = ItemRarityColors.GetRarity(world.Items.Rules, item.ItemId);
        geometryBatch.Begin(screenProj);
        TooltipRenderer.DrawPanel(geometryBatch, in tip, rarity == ItemRarity.Common ? UiPalette.BorderOuter : ItemRarityColors.GetBorder(rarity));
        geometryBatch.End();
        spriteBatch.Begin(DepthSortMode.Immediate, transformMatrix: screenProj);
        TooltipRenderer.DrawLines(spriteBatch, fonts, lines, in tip);
        spriteBatch.End();
    }

    // The catalog value line exactly as ItemTooltipBuilder words it.
    private static string? ValueLine(IWorldReadModel world, in ItemSlot item) =>
        !world.Items.Rules.ItemCatalog.TryGet(item.ItemId, out ItemCatalogEntry? entry) || entry.BasePrice <= 0
            ? null
            : item.Quantity > 1
                ? GameText.Format(
                    "tooltip.value_stack",
                    new TextArg("price", entry.BasePrice),
                    new TextArg("total", entry.BasePrice * item.Quantity),
                    new TextArg("count", item.Quantity))
                : GameText.Format("tooltip.value", new TextArg("price", entry.BasePrice));
}
